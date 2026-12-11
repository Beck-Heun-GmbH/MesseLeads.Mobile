using System.Diagnostics;
using System.Text.Json;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

/// <summary>Ausgang einer Anmeldung mit Geraete-PIN.</summary>
public enum PinCheckResult
{
    Success,
    WrongPin,

    /// <summary>Zu viele Fehlversuche - nur das Passwort hilft weiter.</summary>
    Locked,

    /// <summary>Die letzte Anmeldung mit Passwort ist laenger als 7 Tage her.</summary>
    Expired,

    /// <summary>Fuer diesen Benutzer ist keine PIN vergeben.</summary>
    NoPin
}

public sealed record PinCheck(PinCheckResult Result, DeviceAccount? Account = null, int RemainingAttempts = 0);

/// <summary>
/// Modus "Geteiltes Geraet": die Benutzer dieses Geraets, ihre PINs und ihre
/// Geraete-Token.
/// </summary>
/// <remarks>
/// Alles liegt in einem Eintrag des Schluesselbunds (<see cref="ISecureStore"/>),
/// nur auf diesem Geraet. Ein- und ausschalten darf den Modus nur ein Admin;
/// das prueft <see cref="AppLoginService.SetSharedDeviceModeAsync"/>.
/// </remarks>
public sealed class SharedDeviceService
{
    private const string AccountsKey = "shared_device_accounts";

    private readonly ISecureStore _secureStore;
    private readonly AuthSessionService _sessionService;
    private readonly OfflineLoginService _offlineLoginService;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SharedDeviceService(
        ISecureStore secureStore,
        AuthSessionService sessionService,
        OfflineLoginService offlineLoginService)
    {
        _secureStore = secureStore;
        _sessionService = sessionService;
        _offlineLoginService = offlineLoginService;
    }

    public Task<bool> IsEnabledAsync() => _sessionService.IsSharedDeviceAsync();

    /// <summary>
    /// Schaltet den Modus um. Beim Ausschalten verlieren alle PINs ihre
    /// Gueltigkeit; die Geraete-Token bleiben, bis die offenen Leads ihrer
    /// Besitzer hochgeladen sind.
    /// </summary>
    internal async Task SetEnabledAsync(bool enabled)
    {
        await _secureStore.SetAsync(AuthSessionService.SharedDeviceModeKey, enabled ? "true" : "false");

        if (!enabled)
        {
            await UpdateAllAsync(account =>
            {
                ClearPin(account);
                account.IsRemoved = true;
            });
        }
    }

    public async Task<IReadOnlyList<DeviceAccount>> GetAccountsAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return await ReadAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DeviceAccount?> GetAsync(int userId) =>
        (await GetAccountsAsync()).FirstOrDefault(x => x.UserId == userId);

    /// <summary>
    /// Die Benutzer fuer die Auswahl auf der Loginseite, nach Anzeigename.
    /// </summary>
    public async Task<IReadOnlyList<DeviceAccount>> GetPinAccountsAsync()
    {
        if (!await IsEnabledAsync())
        {
            return [];
        }

        var now = await _offlineLoginService.GetEffectiveNowAsync();

        return (await GetAccountsAsync())
            .Where(x => x.CanSignInWithPinAt(now))
            .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Vermerkt eine Anmeldung mit Passwort. Sie startet die 7 Tage der PIN
    /// neu und hebt eine Sperre nach Fehlversuchen auf - mit einer neuen PIN.
    /// </summary>
    public Task RecordPasswordLoginAsync(int userId, string userName, string displayName, bool isAdmin) =>
        UpdateAsync(userId, account =>
        {
            account.UserName = userName;
            account.DisplayName = string.IsNullOrWhiteSpace(displayName) ? userName : displayName;
            account.IsAdmin = isAdmin;
            account.LastPasswordLoginUtc = DateTime.UtcNow;
            account.IsRemoved = false;

            if (account.IsPinLocked)
            {
                ClearPin(account);
            }
        }, createIfMissing: true);

    public Task SaveDeviceTokenAsync(int userId, string deviceToken, DateTime? expiresUtc) =>
        UpdateAsync(userId, account =>
        {
            account.DeviceToken = deviceToken;
            account.DeviceTokenExpiresUtc = expiresUtc;
        });

    public Task UpdateDeviceTokenExpiryAsync(int userId, DateTime? expiresUtc) =>
        UpdateAsync(userId, account =>
        {
            if (expiresUtc is not null)
            {
                account.DeviceTokenExpiresUtc = expiresUtc;
            }
        });

    /// <summary>
    /// Der Server hat das Geraete-Token abgelehnt - widerrufen, Benutzer
    /// gesperrt oder Passwort geaendert. Dann gilt auch die PIN nicht mehr.
    /// </summary>
    public Task ForgetDeviceTokenAsync(int userId) =>
        UpdateAsync(userId, account =>
        {
            account.DeviceToken = null;
            account.DeviceTokenExpiresUtc = null;
            ClearPin(account);
        });

    public async Task<DevicePinProblem> SetPinAsync(int userId, string pin)
    {
        var problem = DevicePin.Check(pin);
        if (problem != DevicePinProblem.None)
        {
            return problem;
        }

        var (salt, hash) = DevicePin.CreateHash(pin);
        await UpdateAsync(userId, account =>
        {
            account.PinSalt = salt;
            account.PinHash = hash;
            account.FailedPinAttempts = 0;
        });

        return DevicePinProblem.None;
    }

    /// <summary>Braucht der Benutzer (wieder) eine PIN?</summary>
    public async Task<bool> NeedsPinAsync(int userId) =>
        await IsEnabledAsync() &&
        await GetAsync(userId) is { IsRemoved: false } account &&
        !account.HasPin;

    public async Task<PinCheck> VerifyPinAsync(int userId, string pin)
    {
        await _gate.WaitAsync();
        try
        {
            var accounts = await ReadAsync();
            var account = accounts.FirstOrDefault(x => x.UserId == userId);

            if (account is null || !account.HasPin)
            {
                return new PinCheck(PinCheckResult.NoPin);
            }

            // Gesperrt wird vor der Pruefung: Auch ein Treffer verraet dann nichts.
            if (account.IsPinLocked)
            {
                return new PinCheck(PinCheckResult.Locked, account);
            }

            if (!DevicePin.Matches(pin, account.PinSalt, account.PinHash))
            {
                account.FailedPinAttempts++;
                await WriteAsync(accounts);

                return account.IsPinLocked
                    ? new PinCheck(PinCheckResult.Locked, account)
                    : new PinCheck(
                        PinCheckResult.WrongPin,
                        account,
                        DevicePin.MaximumAttempts - account.FailedPinAttempts);
            }

            account.FailedPinAttempts = 0;
            await WriteAsync(accounts);

            // Die Frist erst nach der PIN pruefen, mit der spaetesten je
            // gesehenen Zeit: Eine zurueckgestellte Uhr verlaengert sie nicht.
            var now = await _offlineLoginService.GetEffectiveNowAsync();

            return account.CanSignInWithPinAt(now)
                ? new PinCheck(PinCheckResult.Success, account)
                : new PinCheck(PinCheckResult.Expired, account);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Nimmt einen Benutzer aus der Auswahl - nur fuer Admins.
    /// </summary>
    /// <remarks>
    /// Liegen von ihm noch Leads auf dem Geraet, bleibt sein Geraete-Token,
    /// bis sie hochgeladen sind. Sonst gingen sie verloren.
    /// </remarks>
    public async Task RemoveUserAsync(int userId, bool hasPendingLeads)
    {
        if (hasPendingLeads)
        {
            await UpdateAsync(userId, account =>
            {
                ClearPin(account);
                account.IsRemoved = true;
            });
            return;
        }

        await ChangeListAsync(accounts => accounts.RemoveAll(x => x.UserId == userId));
    }

    /// <summary>
    /// Raeumt entfernte Konten weg, sobald von ihnen nichts mehr hochzuladen ist.
    /// </summary>
    public Task PruneAsync(IReadOnlySet<string> ownersWithPendingWork) =>
        ChangeListAsync(accounts => accounts.RemoveAll(x =>
            x.IsRemoved && !ownersWithPendingWork.Contains(x.OwnerKey)));

    private static void ClearPin(DeviceAccount account)
    {
        account.PinSalt = null;
        account.PinHash = null;
        account.FailedPinAttempts = 0;
    }

    private Task UpdateAsync(int userId, Action<DeviceAccount> change, bool createIfMissing = false) =>
        ChangeListAsync(accounts =>
        {
            var account = accounts.FirstOrDefault(x => x.UserId == userId);
            if (account is null)
            {
                if (!createIfMissing)
                {
                    return;
                }

                account = new DeviceAccount { UserId = userId };
                accounts.Add(account);
            }

            change(account);
        });

    private Task UpdateAllAsync(Action<DeviceAccount> change) =>
        ChangeListAsync(accounts => accounts.ForEach(change));

    private async Task ChangeListAsync(Action<List<DeviceAccount>> change)
    {
        await _gate.WaitAsync();
        try
        {
            var accounts = await ReadAsync();
            change(accounts);
            await WriteAsync(accounts);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<DeviceAccount>> ReadAsync()
    {
        try
        {
            var raw = await _secureStore.GetAsync(AccountsKey);
            return string.IsNullOrWhiteSpace(raw)
                ? []
                : JsonSerializer.Deserialize<List<DeviceAccount>>(raw) ?? [];
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Benutzer des Geraets konnten nicht gelesen werden: " + ex);
            return [];
        }
    }

    private Task WriteAsync(List<DeviceAccount> accounts) =>
        _secureStore.SetAsync(AccountsKey, JsonSerializer.Serialize(accounts));
}
