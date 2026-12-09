using System.Diagnostics;
using System.Text.Json;
using MesseLeads.Mobile.Models;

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
    WrongCredentials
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
    private const string CredentialKey = "offline_login";

    public async Task<OfflineLoginCredential?> GetAsync()
    {
        try
        {
            var raw = await SecureStorage.GetAsync(CredentialKey);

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
    }

    public async Task<(OfflineLoginResult Result, OfflineLoginCredential? Credential)> VerifyAsync(
        string userName,
        string password)
    {
        if (await GetAsync() is not { } credential)
        {
            return (OfflineLoginResult.NoCredential, null);
        }

        if (!credential.Matches(userName, password))
        {
            return (OfflineLoginResult.WrongCredentials, null);
        }

        // Die Frist erst nach dem Passwort pruefen: Sonst verraet die Meldung
        // "Offline-Frist abgelaufen" auch dem Falschen, dass hier jemand
        // angemeldet war.
        return credential.IsExpiredAt(DateTime.UtcNow)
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

        return credential.IsExpiredAt(DateTime.UtcNow)
            ? (OfflineLoginResult.Expired, null)
            : (OfflineLoginResult.Success, credential);
    }

    public void Clear()
    {
        try
        {
            SecureStorage.Remove(CredentialKey);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Offline-Nachweis konnte nicht entfernt werden: " + ex);
        }
    }

    private static async Task WriteAsync(OfflineLoginCredential credential)
    {
        try
        {
            await SecureStorage.SetAsync(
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
