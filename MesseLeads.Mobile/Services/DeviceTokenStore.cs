using System.Diagnostics;
using System.Globalization;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Haelt das langlebige Geraete-Token, mit dem sich die App nach einer
/// Biometrie-Pruefung ein frisches Sitzungs-Token holt.
/// </summary>
/// <remarks>
/// Abgelegt wird es im SecureStorage von MAUI, also im Android Keystore
/// beziehungsweise in der iOS Keychain. Das Passwort selbst liegt bewusst
/// nirgends auf dem Geraet: Es gilt auch am Portal, waehrend dieses Token nur
/// fuer dieses eine Geraet gilt und im Portal einzeln widerrufen werden kann.
///
/// Wo das Geraet es kann (iOS), liegt das Token selbst biometrisch geschuetzt
/// im <see cref="IBiometricVault"/> und ist nur nach Face ID oder Touch ID
/// lesbar. Im SecureStorage steht dann nur eine Markierung. Tokens aus
/// frueheren Versionen wandern bei der naechsten biometrischen Anmeldung
/// dorthin.
/// </remarks>
public sealed class DeviceTokenStore
{
    private readonly ISecureStore _secureStore;
    private readonly IBiometricVault _vault;

    /// <summary>
    /// Das zuletzt entsperrte Token, nur im Speicher. Damit holt die App eine
    /// Offline-Sitzung zurueck, sobald wieder Netz da ist, ohne noch einmal
    /// nach dem Gesicht zu fragen - entsperrt ist sie in dem Moment ja schon.
    /// </summary>
    private string? _unlockedToken;

    public DeviceTokenStore(ISecureStore secureStore, IBiometricVault vault)
    {
        _secureStore = secureStore;
        _vault = vault;
    }

    private const string TokenKey = "device_login_token";
    private const string ExpiresKey = "device_login_expires";
    private const string UserNameKey = "device_login_user";
    private const string ProtectedKey = "device_login_protected";

    /// <summary>
    /// Das Token, soweit es sich ohne Biometrie-Abfrage lesen laesst: das
    /// ungeschuetzte aus dem SecureStorage oder das in dieser Sitzung bereits
    /// entsperrte.
    /// </summary>
    public async Task<string?> GetTokenAsync()
    {
        if (await IsExpiredAsync())
        {
            return null;
        }

        if (await IsProtectedAsync())
        {
            return _unlockedToken;
        }

        var token = await ReadAsync(TokenKey);

        return string.IsNullOrWhiteSpace(token) ? null : token;
    }

    /// <summary>Ob das Token biometrisch geschuetzt abgelegt ist.</summary>
    public async Task<bool> IsProtectedAsync() =>
        _vault.IsSupported && await ReadAsync(ProtectedKey) == "1";

    /// <summary>
    /// Holt das geschuetzte Token; zeigt dafuer die Biometrie-Abfrage.
    /// </summary>
    public async Task<VaultReadResult> UnlockAsync(string reason, CancellationToken cancellationToken = default)
    {
        if (await IsExpiredAsync() || !await IsProtectedAsync())
        {
            return new VaultReadResult(VaultReadStatus.Invalidated);
        }

        var result = await _vault.ReadAsync(reason, cancellationToken);

        switch (result.Status)
        {
            case VaultReadStatus.Success when !string.IsNullOrWhiteSpace(result.Secret):
                _unlockedToken = result.Secret;
                return result;

            case VaultReadStatus.Success:
            case VaultReadStatus.Invalidated:
                // Ohne lesbaren Eintrag ist die Anmeldung ohne Passwort hin.
                // Die Markierung muss mit weg, sonst bliebe der Knopf auf der
                // Loginseite stehen und fuehrte jedes Mal ins Leere.
                Clear();
                return new VaultReadResult(VaultReadStatus.Invalidated);

            default:
                return result;
        }
    }

    /// <summary>
    /// Legt ein bisher ungeschuetzt gespeichertes Token in den geschuetzten
    /// Speicher. Gelingt das nicht, bleibt alles, wie es war.
    /// </summary>
    public async Task ProtectAsync(string token)
    {
        if (!_vault.IsSupported || await IsProtectedAsync())
        {
            return;
        }

        if (await _vault.SaveAsync(token))
        {
            await _secureStore.SetAsync(ProtectedKey, "1");
            Remove(TokenKey);
            _unlockedToken = token;
        }
    }

    private async Task<bool> IsExpiredAsync() =>
        await GetExpiresUtcAsync() is { } expires && expires <= DateTime.UtcNow;

    public async Task<DateTime?> GetExpiresUtcAsync()
    {
        var raw = await ReadAsync(ExpiresKey);

        return DateTime.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var value)
            ? value.ToUniversalTime()
            : null;
    }

    /// <summary>Benutzername zur Anzeige auf der Loginseite.</summary>
    public Task<string?> GetUserNameAsync()
    {
        return ReadAsync(UserNameKey);
    }

    /// <summary>
    /// Ob die Anmeldung ohne Passwort eingerichtet und nicht abgelaufen ist.
    /// Fragt nie nach Biometrie.
    /// </summary>
    public async Task<bool> HasTokenAsync()
    {
        if (await IsExpiredAsync())
        {
            return false;
        }

        return await IsProtectedAsync() ||
               !string.IsNullOrWhiteSpace(await ReadAsync(TokenKey));
    }

    public async Task SaveAsync(string token, DateTime? expiresUtc, string userName)
    {
        // Geschuetzt, wo es geht; sonst wie bisher im SecureStorage.
        if (_vault.IsSupported && await _vault.SaveAsync(token))
        {
            await _secureStore.SetAsync(ProtectedKey, "1");
            Remove(TokenKey);
        }
        else
        {
            Remove(ProtectedKey);
            await _secureStore.SetAsync(TokenKey, token);
        }

        _unlockedToken = token;
        await _secureStore.SetAsync(UserNameKey, userName);

        if (expiresUtc is { } expires)
        {
            await _secureStore.SetAsync(ExpiresKey, expires.ToUniversalTime().ToString("O"));
        }
    }

    /// <summary>
    /// Schiebt nur die Frist nach, wenn der Server beim Erneuern eine neue
    /// meldet. Das Token selbst bleibt dasselbe.
    /// </summary>
    public async Task UpdateExpiryAsync(DateTime? expiresUtc)
    {
        if (expiresUtc is not { } expires)
        {
            return;
        }

        try
        {
            await _secureStore.SetAsync(ExpiresKey, expires.ToUniversalTime().ToString("O"));
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Frist des Geraete-Tokens konnte nicht gespeichert werden: " + ex);
        }
    }

    public void Clear()
    {
        _unlockedToken = null;
        Remove(TokenKey);
        Remove(ExpiresKey);
        Remove(UserNameKey);
        Remove(ProtectedKey);

        try
        {
            _vault.Delete();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Geschuetztes Geraete-Token konnte nicht entfernt werden: " + ex);
        }
    }

    private async Task<string?> ReadAsync(string key)
    {
        try
        {
            return await _secureStore.GetAsync(key);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SecureStorage konnte '{key}' nicht lesen: {ex}");
            return null;
        }
    }

    private void Remove(string key)
    {
        try
        {
            _secureStore.Remove(key);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SecureStorage konnte '{key}' nicht entfernen: {ex}");
        }
    }
}
