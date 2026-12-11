using System.Diagnostics;
using System.Text.Json;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Ergebnis einer Anmeldung ohne Verbindung.
/// </summary>
public enum OfflineLoginResult
{
    /// <summary>Nachweis vorhanden, Eingabe passt, Frist laeuft noch.</summary>
    Success,

    /// <summary>Auf diesem Geraet war noch nie jemand online angemeldet.</summary>
    NoCredential,

    /// <summary>Die letzte Online-Anmeldung ist zu lange her.</summary>
    Expired,

    /// <summary>Benutzername oder Passwort passen nicht zum Nachweis.</summary>
    WrongCredentials,

    /// <summary>Zu viele Fehlversuche; die Offline-Anmeldung ist kurz gesperrt.</summary>
    LockedOut
}

/// <summary>
/// Haelt den lokalen Nachweis, mit dem die App ohne Verbindung aufgeht.
/// </summary>
/// <remarks>
/// Genau ein Nachweis je Geraet, naemlich der des zuletzt online angemeldeten
/// Benutzers. Auf einem Standgeraet, das reihum benutzt wird, kann sich damit
/// ohne Netz nur der zuletzt Angemeldete wieder hereinlassen - gewollt, denn
/// mehrere parallele Nachweise waeren mehrere Passwortabdruecke auf einem
/// Geraet, das in einer Messehalle herumliegt.
/// </remarks>
public sealed class OfflineLoginService
{
    private readonly ISecureStore _secureStore;

    public OfflineLoginService(ISecureStore secureStore)
    {
        _secureStore = secureStore;
    }

    private const string CredentialKey = "offline_login";
    private const string GuardKey = "offline_login_guard";

    /// <summary>Restdauer der Sperre nach dem letzten <see cref="VerifyAsync"/>.</summary>
    public TimeSpan? LastLockout { get; private set; }

    public async Task<OfflineLoginCredential?> GetAsync()
    {
        try
        {
            var raw = await _secureStore.GetAsync(CredentialKey);

            return string.IsNullOrWhiteSpace(raw)
                ? null
                : JsonSerializer.Deserialize<OfflineLoginCredential>(raw);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Offline-Nachweis konnte nicht gelesen werden: " + ex);
            return null;
        }
    }

    /// <summary>
    /// Legt den Nachweis nach einer erfolgreichen Anmeldung am Server an.
    /// </summary>
    public async Task SaveAsync(
        string userName,
        string password,
        int userId,
        string displayName,
        bool isAdmin)
    {
        var credential = OfflineLoginCredential.Create(
            userName,
            password,
            userId,
            displayName,
            isAdmin,
            DateTime.UtcNow);

        await WriteAsync(credential);
        await ResetGuardAsync();
    }

    /// <summary>
    /// Setzt die Offline-Frist neu, ohne den Passwortabdruck anzufassen.
    /// </summary>
    /// <remarks>
    /// Fuer die Anmeldung per Geraete-Token: Dort wird kein Passwort getippt,
    /// die Verbindung zum Server stand aber nachweislich. Genau das verlaengert
    /// die Frist.
    /// </remarks>
    public async Task TouchAsync()
    {
        if (await GetAsync() is not { } credential)
        {
            return;
        }

        await WriteAsync(new OfflineLoginCredential
        {
            UserName = credential.UserName,
            UserId = credential.UserId,
            DisplayName = credential.DisplayName,
            IsAdmin = credential.IsAdmin,
            Salt = credential.Salt,
            Hash = credential.Hash,
            LastOnlineLoginUtc = DateTime.UtcNow
        });

        await ResetGuardAsync();
    }

    /// <summary>
    /// Merkt sich die aktuelle Uhrzeit als spaeteste gesehene.
    /// </summary>
    /// <remarks>
    /// Beim Start und beim Zurueckkehren der App aufrufen. Je oefter die App
    /// die Zeit sieht, desto weniger bringt es, die Uhr zurueckzustellen.
    /// </remarks>
    public async Task ObserveClockAsync()
    {
        var guard = await ReadGuardAsync();
        var before = guard.LastSeenUtc;
        guard.Observe(DateTime.UtcNow);

        if (guard.LastSeenUtc != before)
        {
            await WriteGuardAsync(guard);
        }
    }

    public async Task<(OfflineLoginResult Result, OfflineLoginCredential? Credential)> VerifyAsync(
        string userName,
        string password)
    {
        LastLockout = null;

        if (await GetAsync() is not { } credential)
        {
            return (OfflineLoginResult.NoCredential, null);
        }

        var nowUtc = DateTime.UtcNow;
        var guard = await ReadGuardAsync();

        // Gesperrt wird vor der Passwortpruefung: Waehrend der Sperre soll
        // auch ein Treffer nichts verraten.
        if (guard.IsLockedAt(nowUtc))
        {
            LastLockout = guard.RemainingLockout(nowUtc);
            return (OfflineLoginResult.LockedOut, null);
        }

        if (!credential.Matches(userName, password))
        {
            guard.RegisterFailure(nowUtc);
            await WriteGuardAsync(guard);
            LastLockout = guard.RemainingLockout(nowUtc);

            return (LastLockout is null
                ? OfflineLoginResult.WrongCredentials
                : OfflineLoginResult.LockedOut, null);
        }

        guard.RegisterSuccess(nowUtc);
        await WriteGuardAsync(guard);

        // Die Frist erst nach dem Passwort pruefen: Sonst verraet die Meldung
        // "Offline-Frist abgelaufen" auch dem Falschen, dass hier jemand
        // angemeldet war. Gerechnet wird mit der spaetesten je gesehenen Zeit,
        // damit eine zurueckgestellte Uhr die Frist nicht verlaengert.
        return credential.IsExpiredAt(guard.EffectiveNow(nowUtc))
            ? (OfflineLoginResult.Expired, null)
            : (OfflineLoginResult.Success, credential);
    }

    /// <summary>
    /// Pruefung ohne Passwort, fuer das Entsperren per Biometrie.
    /// </summary>
    /// <remarks>
    /// Das Betriebssystem hat den Geraetebesitzer da bereits geprueft; ein
    /// zweites Geheimnis abzufragen waere der Sinn der Sache zuwider.
    /// </remarks>
    public async Task<(OfflineLoginResult Result, OfflineLoginCredential? Credential)> UnlockAsync()
    {
        if (await GetAsync() is not { } credential)
        {
            return (OfflineLoginResult.NoCredential, null);
        }

        var nowUtc = DateTime.UtcNow;
        var guard = await ReadGuardAsync();
        guard.Observe(nowUtc);
        await WriteGuardAsync(guard);

        return credential.IsExpiredAt(guard.EffectiveNow(nowUtc))
            ? (OfflineLoginResult.Expired, null)
            : (OfflineLoginResult.Success, credential);
    }

    public void Clear()
    {
        try
        {
            _secureStore.Remove(CredentialKey);
            _secureStore.Remove(GuardKey);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Offline-Nachweis konnte nicht entfernt werden: " + ex);
        }
    }

    /// <summary>
    /// Die spaeteste je gesehene Zeit, mindestens aber jetzt.
    /// </summary>
    /// <remarks>
    /// Fuer Fristen, die eine zurueckgestellte Uhr nicht verlaengern darf -
    /// etwa die der Geraete-PIN.
    /// </remarks>
    public async Task<DateTime> GetEffectiveNowAsync()
    {
        var guard = await ReadGuardAsync();
        return guard.EffectiveNow(DateTime.UtcNow);
    }

    private async Task<OfflineLoginGuard> ReadGuardAsync()
    {
        try
        {
            var raw = await _secureStore.GetAsync(GuardKey);

            return string.IsNullOrWhiteSpace(raw)
                ? new OfflineLoginGuard()
                : JsonSerializer.Deserialize<OfflineLoginGuard>(raw) ?? new OfflineLoginGuard();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Offline-Sperre konnte nicht gelesen werden: " + ex);
            return new OfflineLoginGuard();
        }
    }

    private async Task WriteGuardAsync(OfflineLoginGuard guard)
    {
        try
        {
            await _secureStore.SetAsync(GuardKey, JsonSerializer.Serialize(guard));
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Offline-Sperre konnte nicht gespeichert werden: " + ex);
        }
    }

    private async Task ResetGuardAsync()
    {
        var guard = await ReadGuardAsync();
        guard.ResetAfterOnlineLogin(DateTime.UtcNow);
        await WriteGuardAsync(guard);
    }

    private async Task WriteAsync(OfflineLoginCredential credential)
    {
        try
        {
            await _secureStore.SetAsync(
                CredentialKey,
                JsonSerializer.Serialize(credential));
        }
        catch (Exception ex)
        {
            // Ohne Nachweis bleibt die App benutzbar, nur eben nicht offline.
            Debug.WriteLine("Offline-Nachweis konnte nicht gespeichert werden: " + ex);
        }
    }
}
