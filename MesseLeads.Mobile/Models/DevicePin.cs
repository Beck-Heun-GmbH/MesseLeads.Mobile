using System.Security.Cryptography;

namespace MesseLeads.Mobile.Models;

/// <summary>Warum eine PIN nicht angenommen wird.</summary>
public enum DevicePinProblem
{
    None,

    /// <summary>Weniger als 4 oder mehr als 8 Stellen.</summary>
    Length,

    /// <summary>Nicht nur Ziffern.</summary>
    NotDigits,

    /// <summary>Leicht zu erraten: 0000, 1234, 4321, 1212, 123123 und Aehnliches.</summary>
    TooSimple
}

/// <summary>
/// Regeln und Pruefung der Geraete-PIN im Modus "Geteiltes Geraet".
/// </summary>
/// <remarks>
/// Die PIN liegt nie im Klartext auf dem Geraet, nur als PBKDF2-Abdruck mit
/// eigenem Salz - wie der Offline-Nachweis des Passworts. Gegen Durchprobieren
/// schuetzt die Sperre nach <see cref="MaximumAttempts"/> Fehlversuchen.
/// </remarks>
public static class DevicePin
{
    public const int MinimumLength = 4;

    public const int MaximumLength = 8;

    /// <summary>Nach so vielen Fehlversuchen ist die PIN gesperrt; dann hilft nur das Passwort.</summary>
    public const int MaximumAttempts = 5;

    /// <summary>So lange gilt die PIN nach der letzten Anmeldung mit Passwort.</summary>
    public static readonly TimeSpan Validity = TimeSpan.FromDays(7);

    private const int SaltLength = 16;
    private const int HashLength = 32;
    private const int Iterations = 100_000;

    public static DevicePinProblem Check(string? pin)
    {
        if (string.IsNullOrEmpty(pin) || pin.Length < MinimumLength || pin.Length > MaximumLength)
        {
            return DevicePinProblem.Length;
        }

        if (!pin.All(char.IsAsciiDigit))
        {
            return DevicePinProblem.NotDigits;
        }

        return IsTooSimple(pin) ? DevicePinProblem.TooSimple : DevicePinProblem.None;
    }

    /// <summary>
    /// Gleiche Ziffern, auf- oder absteigende Reihen und kurze Wiederholungen.
    /// </summary>
    private static bool IsTooSimple(string pin)
    {
        if (pin.Distinct().Count() == 1)
        {
            return true;
        }

        if (IsStraight(pin, +1) || IsStraight(pin, -1))
        {
            return true;
        }

        // 1212, 2580 2580 ... : ein Muster aus zwei oder drei Ziffern, das sich
        // nur wiederholt.
        for (var unit = 2; unit <= 3; unit++)
        {
            if (pin.Length % unit == 0 && pin.Length > unit &&
                Enumerable.Range(0, pin.Length).All(i => pin[i] == pin[i % unit]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsStraight(string pin, int step)
    {
        for (var i = 1; i < pin.Length; i++)
        {
            if (pin[i] - pin[i - 1] != step)
            {
                return false;
            }
        }

        return true;
    }

    public static (string Salt, string Hash) CreateHash(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        return (Convert.ToBase64String(salt), Convert.ToBase64String(Derive(pin, salt)));
    }

    public static bool Matches(string pin, string? salt, string? hash)
    {
        if (string.IsNullOrEmpty(salt) || string.IsNullOrEmpty(hash))
        {
            return false;
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Derive(pin, Convert.FromBase64String(salt)),
                Convert.FromBase64String(hash));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Derive(string pin, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(pin, salt, Iterations, HashAlgorithmName.SHA256, HashLength);
}
