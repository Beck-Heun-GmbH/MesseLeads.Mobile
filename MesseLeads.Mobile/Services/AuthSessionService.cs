using MesseLeads.Mobile.Models;
using System.Diagnostics;
using System.Globalization;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

public sealed class AuthSessionService
{
    private readonly ISecureStore _secureStore;

    public AuthSessionService(ISecureStore secureStore)
    {
        _secureStore = secureStore;
    }

    private const string TokenKey = "auth_token";
    private const string DisplayNameKey = "display_name";
    private const string UserIdKey = "user_id";
    private const string LoginUtcKey = "login_utc";
    private const string ValidUntilUtcKey = "login_valid_until_utc";
    private const string MustChangePasswordKey = "must_change_password";
    private const string IsAdminKey = "is_admin";
    private const string LastSyncUtcKey = "last_sync_utc";
    private const string OfflineSessionKey = "session_offline";
    private const string LastActivityUtcKey = "last_activity_utc";

    private static readonly TimeSpan SessionDuration = TimeSpan.FromDays(1);

    /// <summary>
    /// So lange darf die App unbenutzt offen bleiben, bevor sie abmeldet.
    /// </summary>
    /// <remarks>
    /// Die Geraete am Stand wechseln zwischen Kollegen. Wer ein iPad liegen
    /// laesst, soll nicht den ganzen Tag unter seinem Namen erfassen lassen.
    /// Die harte Grenze von einem Tag gilt weiterhin.
    /// </remarks>
    public static readonly TimeSpan InactivityLimit = TimeSpan.FromHours(4);

    /// <summary>
    /// Auf einem geteilten Geraet: Wer es liegen laesst, ist nach einer
    /// Viertelstunde abgemeldet, bevor der naechste Kollege unter seinem
    /// Namen erfasst.
    /// </summary>
    public static readonly TimeSpan SharedDeviceInactivityLimit = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Schalter fuer den Modus "Geteiltes Geraet". Gehoert dem Geraet, nicht
    /// der Sitzung - das Abmelden laesst ihn deshalb stehen.
    /// </summary>
    public const string SharedDeviceModeKey = "shared_device_mode";

    public async Task<bool> IsSharedDeviceAsync() =>
        string.Equals(await ReadSecureStorageAsync(SharedDeviceModeKey), "true", StringComparison.OrdinalIgnoreCase);

    public async Task SaveLoginAsync(MobileLoginResponse response, string fallbackDisplayName)
    {
        if (string.IsNullOrWhiteSpace(response.Token))
        {
            throw new InvalidOperationException("LoginResponse enthält kein Token.");
        }

        if (response.UserId is not int userId || userId <= 0)
        {
            throw new InvalidOperationException(LocalizationService.Current.Get("Login_MissingUserId"));
        }

        var now = DateTime.UtcNow;
        var maximumExpiry = now.Add(SessionDuration);
        var serverExpiry = response.ExpiresUtc?.ToUniversalTime() ?? maximumExpiry;
        var validUntil = serverExpiry < maximumExpiry ? serverExpiry : maximumExpiry;

        await _secureStore.SetAsync(TokenKey, response.Token);
        await _secureStore.SetAsync(DisplayNameKey, response.DisplayName ?? fallbackDisplayName);
        await _secureStore.SetAsync(UserIdKey, userId.ToString(CultureInfo.InvariantCulture));
        await _secureStore.SetAsync(LoginUtcKey, now.ToString("O"));
        await _secureStore.SetAsync(ValidUntilUtcKey, validUntil.ToString("O"));
        await _secureStore.SetAsync(MustChangePasswordKey, response.MustChangePassword ? "true" : "false");
        await _secureStore.SetAsync(
            IsAdminKey,
            // Allein der Server entscheidet ueber Admin-Rechte. Frueher galt
            // auch jeder als Admin, der "admin" oder "administrator" hiess -
            // gleich, was der Server meldete.
            response.IsAdmin ? "true" : "false");
        await _secureStore.SetAsync(OfflineSessionKey, "false");
        await _secureStore.SetAsync(LastActivityUtcKey, now.ToString("O"));
    }

    /// <summary>
    /// Oeffnet die App ohne Serverkontakt, gestuetzt auf einen lokal
    /// hinterlegten Nachweis.
    /// </summary>
    /// <remarks>
    /// Ein Sitzungs-Token entsteht dabei ausdruecklich nicht. Alles, was den
    /// Server braucht - der Abgleich voran - bleibt deshalb von allein
    /// liegen, bis wieder eine echte Anmeldung zustande kommt.
    ///
    /// Die Sitzung laeuft wie eine normale nach einem Tag ab. Weiter reicht
    /// sie hoechstens bis zum Ende der Offline-Frist, die am letzten
    /// Online-Login haengt: Wer seit sieben Tagen keine Verbindung hatte, kann
    /// sich auch nicht mehr lokal entsperren.
    /// </remarks>
    public async Task SaveOfflineSessionAsync(OfflineLoginCredential credential)
    {
        var now = DateTime.UtcNow;
        var maximumExpiry = now.Add(SessionDuration);
        var validUntil = credential.ValidUntilUtc < maximumExpiry
            ? credential.ValidUntilUtc
            : maximumExpiry;

        RemoveSecureStorage(TokenKey);

        await _secureStore.SetAsync(DisplayNameKey, credential.DisplayName);
        await _secureStore.SetAsync(
            UserIdKey,
            credential.UserId.ToString(CultureInfo.InvariantCulture));
        await _secureStore.SetAsync(LoginUtcKey, now.ToString("O"));
        await _secureStore.SetAsync(ValidUntilUtcKey, validUntil.ToString("O"));
        await _secureStore.SetAsync(MustChangePasswordKey, "false");
        await _secureStore.SetAsync(IsAdminKey, credential.IsAdmin ? "true" : "false");
        await _secureStore.SetAsync(OfflineSessionKey, "true");
        await _secureStore.SetAsync(LastActivityUtcKey, now.ToString("O"));
    }

    /// <summary>
    /// Haelt fest, dass die App gerade benutzt wurde. Das schiebt die
    /// Abmeldung wegen Inaktivitaet hinaus, nie aber die Tagesgrenze.
    /// </summary>
    public async Task RecordActivityAsync(DateTime utc)
    {
        try
        {
            await _secureStore.SetAsync(LastActivityUtcKey, utc.ToUniversalTime().ToString("O"));
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Letzte Bedienung konnte nicht gespeichert werden: " + ex);
        }
    }

    /// <summary>
    /// Die App ist offen, aber ohne gueltiges Sitzungs-Token.
    /// </summary>
    public async Task<bool> IsOfflineSessionAsync()
    {
        var raw = await ReadSecureStorageAsync(OfflineSessionKey);
        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Darf die App ihre Seiten zeigen - mit oder ohne Serversitzung?
    /// </summary>
    /// <remarks>
    /// Bewusst getrennt von <see cref="HasValidSessionAsync"/>: Diese Frage
    /// entscheidet ueber die Oberflaeche, jene ueber jeden Aufruf, der ein
    /// Token braucht.
    /// </remarks>
    public async Task<bool> IsUnlockedAsync()
    {
        if (await HasValidSessionAsync())
        {
            return true;
        }

        if (!await IsOfflineSessionAsync() || await GetUserIdAsync() is null)
        {
            return false;
        }

        return await GetExpirationUtcAsync() > DateTime.UtcNow;
    }

    public async Task<bool> HasValidSessionAsync()
    {
        try
        {
            var token = await GetTokenAsync();

            if (string.IsNullOrWhiteSpace(token) || await GetUserIdAsync() is null)
            {
                return false;
            }

            return await GetExpirationUtcAsync() > DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Session konnte nicht gelesen werden: " + ex);
            return false;
        }
    }

    public async Task<bool> MustChangePasswordAsync()
    {
        var raw = await ReadSecureStorageAsync(MustChangePasswordKey);
        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<DateTime?> GetExpirationUtcAsync()
    {
        var loginRaw = await ReadSecureStorageAsync(LoginUtcKey);
        var expirationRaw = await ReadSecureStorageAsync(ValidUntilUtcKey);

        if (!DateTime.TryParse(loginRaw, out var login) ||
            !DateTime.TryParse(expirationRaw, out var expiration))
        {
            return null;
        }

        var maximumExpiry = login.ToUniversalTime().Add(SessionDuration);
        var savedExpiry = expiration.ToUniversalTime();
        var expiry = savedExpiry < maximumExpiry ? savedExpiry : maximumExpiry;

        // Ohne Eintrag - Sitzung aus einer frueheren App-Version - zaehlt
        // die Anmeldung als letzte Bedienung.
        var activityRaw = await ReadSecureStorageAsync(LastActivityUtcKey);
        var lastActivity = DateTime.TryParse(activityRaw, out var activity)
            ? activity.ToUniversalTime()
            : login.ToUniversalTime();
        var limit = await IsSharedDeviceAsync() ? SharedDeviceInactivityLimit : InactivityLimit;
        var inactivityExpiry = lastActivity.Add(limit);

        return inactivityExpiry < expiry ? inactivityExpiry : expiry;
    }

    public Task<string?> GetTokenAsync()
    {
        return ReadSecureStorageAsync(TokenKey);
    }

    public async Task<string> GetDisplayNameAsync()
    {
        return await ReadSecureStorageAsync(DisplayNameKey)
               ?? LocalizationService.Current.Get("Common_User");
    }

    public async Task<int?> GetUserIdAsync()
    {
        var raw = await ReadSecureStorageAsync(UserIdKey);

        return int.TryParse(raw, CultureInfo.InvariantCulture, out var userId) && userId > 0
            ? userId
            : null;
    }

    /// <summary>
    /// Stabiler Schluessel des angemeldeten Benutzers. Lokale Leads haengen
    /// daran, damit auf einem geteilten Geraet jeder nur seine eigenen sieht.
    /// </summary>
    /// <remarks>
    /// Für die Zuordnung zählt ausschließlich die Benutzer-ID des Servers.
    /// Ohne diese ID bleiben lokale Leads und der Sync-Verlauf gesperrt.
    /// </remarks>
    public async Task<string?> GetOwnerKeyAsync()
    {
        var userId = await GetUserIdAsync();

        return userId is int id ? "id:" + id.ToString(CultureInfo.InvariantCulture) : null;
    }

    public async Task<bool> IsAdminAsync()
    {
        var raw = await ReadSecureStorageAsync(IsAdminKey);
        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    public Task<string?> GetValueAsync(string key)
    {
        return ReadSecureStorageAsync(key);
    }

    /// <summary>
    /// Zeitpunkt der letzten erfolgreichen Synchronisation.
    /// </summary>
    /// <remarks>
    /// Pro Besitzer abgelegt, wie die Leads selbst. Unter einem gemeinsamen
    /// Schluessel sah auf einem Standgeraet jeder den Lauf seines Vorgaengers
    /// und durfte seine eigenen offenen Leads fuer uebertragen halten.
    /// </remarks>
    public async Task<DateTime?> GetLastSyncUtcAsync()
    {
        var raw = await ReadSecureStorageAsync(await BuildLastSyncKeyAsync());

        return DateTime.TryParse(raw, out var value)
            ? value.ToUniversalTime()
            : null;
    }

    public async Task SetLastSyncUtcAsync(DateTime utc)
    {
        try
        {
            await _secureStore.SetAsync(await BuildLastSyncKeyAsync(), utc.ToString("O"));
        }
        catch (Exception ex)
        {
            // Nur eine Anzeige. Sie darf einen geglueckten Lauf nicht kippen.
            Debug.WriteLine("Sync-Zeitpunkt konnte nicht gespeichert werden: " + ex);
        }
    }

    private async Task<string> BuildLastSyncKeyAsync()
    {
        var ownerKey = await GetOwnerKeyAsync();

        return ownerKey is null
            ? LastSyncUtcKey
            : $"{LastSyncUtcKey}:{ownerKey}";
    }

    /// <summary>
    /// Beendet die laufende Sitzung und schickt zurueck zur Anmeldung.
    /// </summary>
    /// <remarks>
    /// Geraete-Token und Offline-Nachweis bleiben ausdruecklich liegen. Ein
    /// abgelaufenes Sitzungs-Token ist der Normalfall - jeden Morgen einer -
    /// und genau dafuer gibt es die biometrische Anmeldung. Wuerde sie hier
    /// mit abgeraeumt, waere sie nach dem ersten Tag wieder weg.
    ///
    /// Ein vom Server zurueckgewiesenes Token kommt hier ebenfalls an. Auch
    /// dann bleibt das Geraete-Token: Ist es seinerseits widerrufen, scheitert
    /// der naechste Versuch damit, und erst dann wird es geloescht.
    /// </remarks>
    public void EndSession()
    {
        RemoveSecureStorage(TokenKey);
        RemoveSecureStorage(DisplayNameKey);
        RemoveSecureStorage(UserIdKey);
        RemoveSecureStorage(LoginUtcKey);
        RemoveSecureStorage(ValidUntilUtcKey);
        RemoveSecureStorage(MustChangePasswordKey);
        RemoveSecureStorage(IsAdminKey);
        RemoveSecureStorage(OfflineSessionKey);
        RemoveSecureStorage(LastActivityUtcKey);
    }

    private async Task<string?> ReadSecureStorageAsync(string key)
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

    private void RemoveSecureStorage(string key)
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
