using MesseLeads.Mobile.Models;
using System.Diagnostics;
using System.Globalization;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Services;

public sealed class AuthSessionService
{
    private const string TokenKey = "auth_token";
    private const string DisplayNameKey = "display_name";
    private const string UserIdKey = "user_id";
    private const string LoginUtcKey = "login_utc";
    private const string ValidUntilUtcKey = "login_valid_until_utc";
    private const string MustChangePasswordKey = "must_change_password";
    private const string IsAdminKey = "is_admin";
    private const string LastSyncUtcKey = "last_sync_utc";

    private static readonly TimeSpan SessionDuration = TimeSpan.FromDays(1);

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

        await SecureStorage.SetAsync(TokenKey, response.Token);
        await SecureStorage.SetAsync(DisplayNameKey, response.DisplayName ?? fallbackDisplayName);
        await SecureStorage.SetAsync(UserIdKey, userId.ToString(CultureInfo.InvariantCulture));
        await SecureStorage.SetAsync(LoginUtcKey, now.ToString("O"));
        await SecureStorage.SetAsync(ValidUntilUtcKey, validUntil.ToString("O"));
        await SecureStorage.SetAsync(MustChangePasswordKey, response.MustChangePassword ? "true" : "false");
        await SecureStorage.SetAsync(
            IsAdminKey,
            IsAdminLogin(response, fallbackDisplayName) ? "true" : "false");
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
        return savedExpiry < maximumExpiry ? savedExpiry : maximumExpiry;
    }

    public Task<string?> GetTokenAsync()
    {
        return ReadSecureStorageAsync(TokenKey);
    }

    public async Task<string> GetDisplayNameAsync()
    {
        return await ReadSecureStorageAsync(DisplayNameKey) ?? "Benutzer";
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
            await SecureStorage.SetAsync(await BuildLastSyncKeyAsync(), utc.ToString("O"));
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

    public void Logout()
    {
        RemoveSecureStorage(TokenKey);
        RemoveSecureStorage(DisplayNameKey);
        RemoveSecureStorage(UserIdKey);
        RemoveSecureStorage(LoginUtcKey);
        RemoveSecureStorage(ValidUntilUtcKey);
        RemoveSecureStorage(MustChangePasswordKey);
        RemoveSecureStorage(IsAdminKey);
    }

    private static bool IsAdminLogin(
        MobileLoginResponse response,
        string fallbackDisplayName)
    {
        return response.IsAdmin ||
               IsAdminRole(fallbackDisplayName);
    }

    private static bool IsAdminRole(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim();
        return string.Equals(normalized, "admin", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, "administrator", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string?> ReadSecureStorageAsync(string key)
    {
        try
        {
            return await SecureStorage.GetAsync(key);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SecureStorage konnte '{key}' nicht lesen: {ex}");
            return null;
        }
    }

    private static void RemoveSecureStorage(string key)
    {
        try
        {
            SecureStorage.Remove(key);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SecureStorage konnte '{key}' nicht entfernen: {ex}");
        }
    }
}
