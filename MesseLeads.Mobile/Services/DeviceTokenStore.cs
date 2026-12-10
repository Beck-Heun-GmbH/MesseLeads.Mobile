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
/// </remarks>
public sealed class DeviceTokenStore
{
    private readonly ISecureStore _secureStore;

    public DeviceTokenStore(ISecureStore secureStore)
    {
        _secureStore = secureStore;
    }

    private const string TokenKey = "device_login_token";
    private const string ExpiresKey = "device_login_expires";
    private const string UserNameKey = "device_login_user";

    public async Task<string?> GetTokenAsync()
    {
        var token = await ReadAsync(TokenKey);

        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        // Ein abgelaufenes Token spart den vergeblichen Aufruf. Der Server
        // prueft die Frist ohnehin selbst noch einmal.
        if (await GetExpiresUtcAsync() is { } expires && expires <= DateTime.UtcNow)
        {
            return null;
        }

        return token;
    }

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

    public async Task<bool> HasTokenAsync()
    {
        return await GetTokenAsync() is not null;
    }

    public async Task SaveAsync(string token, DateTime? expiresUtc, string userName)
    {
        await _secureStore.SetAsync(TokenKey, token);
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
        Remove(TokenKey);
        Remove(ExpiresKey);
        Remove(UserNameKey);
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
