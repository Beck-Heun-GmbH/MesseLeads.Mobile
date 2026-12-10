using System.Text.RegularExpressions;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Prueft die Form von E-Mail, Telefonnummer und Postleitzahl.
/// </summary>
/// <remarks>
/// Die Pruefung warnt nur, sie blockiert nichts: Am Stand ist ein Lead mit
/// einer zweifelhaften Nummer besser als keiner. Deshalb ist sie bewusst
/// grosszuegig - sie soll Tippfehler und Lesefehler der Texterkennung finden,
/// nicht jede denkbare Schreibweise ablehnen. Ein leeres Feld ist immer in
/// Ordnung; ob es gefuellt sein muss, regeln die Pflichtfelder.
/// </remarks>
public static partial class LeadFieldFormat
{
    public static bool IsValidEmail(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) || EmailPattern().IsMatch(text);
    }

    /// <summary>
    /// Ziffern mit den ueblichen Trennzeichen, ein "+" nur am Anfang, 6 bis 20 Ziffern.
    /// </summary>
    public static bool IsValidPhone(string? value)
    {
        var text = value?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        if (!PhonePattern().IsMatch(text))
        {
            return false;
        }

        var digits = text.Count(char.IsAsciiDigit);
        return digits is >= 6 and <= 20;
    }

    /// <summary>
    /// Postleitzahl passend zum Land. Fuer Laender ohne bekannte Regel und
    /// ohne Land wird nichts beanstandet.
    /// </summary>
    public static bool IsValidZipCode(string? value, string? country)
    {
        var text = value?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        return NormalizeCountry(country) switch
        {
            "de" => FiveDigits().IsMatch(text),
            "at" or "ch" or "be" or "dk" or "lu" => FourDigits().IsMatch(text),
            "nl" => DutchZip().IsMatch(text),
            _ => true
        };
    }

    private static string? NormalizeCountry(string? country)
    {
        var text = country?.Trim().ToLowerInvariant();

        return text switch
        {
            "deutschland" or "germany" or "de" or "d" or "deu" or "bundesrepublik deutschland" => "de",
            "österreich" or "oesterreich" or "austria" or "at" or "a" or "aut" => "at",
            "schweiz" or "switzerland" or "ch" or "che" => "ch",
            "belgien" or "belgium" or "be" => "be",
            "dänemark" or "daenemark" or "denmark" or "dk" => "dk",
            "luxemburg" or "luxembourg" or "lu" or "l" => "lu",
            "niederlande" or "netherlands" or "nl" or "holland" => "nl",
            _ => null
        };
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s.]{2,}$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\+?[0-9 ()\-/.]+$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[0-9]{5}$")]
    private static partial Regex FiveDigits();

    [GeneratedRegex(@"^[0-9]{4}$")]
    private static partial Regex FourDigits();

    [GeneratedRegex(@"^[0-9]{4} ?[A-Za-z]{2}$")]
    private static partial Regex DutchZip();
}
