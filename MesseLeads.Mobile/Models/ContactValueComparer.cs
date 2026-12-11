using System.Text;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Ob zwei Werte eines Kontaktfelds dasselbe meinen.
/// </summary>
/// <remarks>
/// Ein Konflikt soll nur dann gemeldet werden, wenn die Werte wirklich
/// auseinandergehen. "0211 1234567" auf der Karte und "+49 211 1234567" im
/// Code sind dieselbe Nummer; dafuer den Benutzer zu fragen, waere Laerm.
/// </remarks>
public static class ContactValueComparer
{
    public static bool AreEquivalent(string field, string? left, string? right)
    {
        var a = Simplify(left);
        var b = Simplify(right);

        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return field switch
        {
            nameof(ContactFields.Phone) or nameof(ContactFields.Mobile) => SamePhoneNumber(a, b),
            nameof(ContactFields.Website) => string.Equals(BareHost(a), BareHost(b), StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static string Simplify(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var builder = new StringBuilder(value.Length);
        var lastWasSpace = false;

        foreach (var character in value.Trim())
        {
            if (char.IsWhiteSpace(character))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            builder.Append(character);
            lastWasSpace = false;
        }

        return builder.ToString();
    }

    /// <summary>
    /// Gleiche Ziffern, wobei Vorwahl ins Ausland und fuehrende Null einander
    /// ersetzen duerfen: Die kuerzere Nummer muss das Ende der laengeren sein
    /// und darf nur um eine Laendervorwahl kuerzer sein.
    /// </summary>
    private static bool SamePhoneNumber(string left, string right)
    {
        var a = new string(left.Where(char.IsAsciiDigit).ToArray()).TrimStart('0');
        var b = new string(right.Where(char.IsAsciiDigit).ToArray()).TrimStart('0');

        if (a.Length < 6 || b.Length < 6)
        {
            return false;
        }

        if (a == b)
        {
            return true;
        }

        var (longer, shorter) = a.Length >= b.Length ? (a, b) : (b, a);

        return longer.Length - shorter.Length <= 3 && longer.EndsWith(shorter, StringComparison.Ordinal);
    }

    private static string BareHost(string value)
    {
        var host = value.Trim().TrimEnd('/');

        foreach (var prefix in new[] { "https://", "http://" })
        {
            if (host.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                host = host[prefix.Length..];
            }
        }

        return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
    }
}
