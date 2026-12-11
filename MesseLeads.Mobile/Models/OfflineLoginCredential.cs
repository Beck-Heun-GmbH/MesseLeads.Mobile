using System.Security.Cryptography;
using System.Text;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Nachweis, mit dem sich jemand auf diesem Geraet auch ohne Verbindung
/// anmelden kann - vorausgesetzt, er war hier schon einmal online.
/// </summary>
/// <remarks>
/// Gespeichert wird ausdruecklich nicht das Passwort, sondern nur ein
/// PBKDF2-Abdruck davon. Damit laesst sich eine Eingabe pruefen, aber kein
/// Passwort zurueckgewinnen - wichtig, weil dasselbe Passwort auch am Portal
/// gilt. Fuer die Anmeldung am Server taugt der Abdruck folglich nicht; dafuer
/// gibt es das Geraete-Token.
///
/// Die Frist haengt bewusst am letzten Online-Login und nicht am letzten
/// Entsperren: Sonst koennte ein im Portal gesperrter Benutzer auf einem nie
/// wieder verbundenen Geraet unbegrenzt weiterarbeiten.
/// </remarks>
public sealed class OfflineLoginCredential
{
    private const int SaltLength = 16;
    private const int HashLength = 32;
    private const int Iterations = 210_000;

    /// <summary>Wie lange nach der letzten Online-Anmeldung offline gearbeitet werden darf.</summary>
    public static readonly TimeSpan MaximumAge = TimeSpan.FromDays(7);

    public string UserName { get; init; } = "";

    public int UserId { get; init; }

    public string DisplayName { get; init; } = "";

    public bool IsAdmin { get; init; }

    /// <summary>Base64, je Anmeldung neu gezogen.</summary>
    public string Salt { get; init; } = "";

    /// <summary>Base64 des PBKDF2-Abdrucks.</summary>
    public string Hash { get; init; } = "";

    public DateTime LastOnlineLoginUtc { get; init; }

    public DateTime ValidUntilUtc => LastOnlineLoginUtc.Add(MaximumAge);

    public bool IsExpiredAt(DateTime utcNow)
    {
        return utcNow >= ValidUntilUtc;
    }

    public static OfflineLoginCredential Create(
        string userName,
        string password,
        int userId,
        string displayName,
        bool isAdmin,
        DateTime lastOnlineLoginUtc)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltLength);

        return new OfflineLoginCredential
        {
            UserName = userName.Trim(),
            UserId = userId,
            DisplayName = displayName,
            IsAdmin = isAdmin,
            Salt = Convert.ToBase64String(salt),
            Hash = Convert.ToBase64String(DeriveHash(password, salt)),
            LastOnlineLoginUtc = lastOnlineLoginUtc
        };
    }

    /// <summary>
    /// Prueft Benutzername und Passwort gegen den gespeicherten Abdruck.
    /// </summary>
    /// <remarks>
    /// Der Vergleich laeuft ueber FixedTimeEquals, damit die Dauer der Pruefung
    /// nichts ueber den gespeicherten Abdruck verraet.
    /// </remarks>
    public bool Matches(string userName, string password)
    {
        if (!string.Equals(UserName, userName?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrEmpty(password) ||
            string.IsNullOrEmpty(Salt) ||
            string.IsNullOrEmpty(Hash))
        {
            return false;
        }

        byte[] salt;
        byte[] expected;

        try
        {
            salt = Convert.FromBase64String(Salt);
            expected = Convert.FromBase64String(Hash);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            DeriveHash(password, salt),
            expected);
    }

    private static byte[] DeriveHash(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashLength);
    }
}
