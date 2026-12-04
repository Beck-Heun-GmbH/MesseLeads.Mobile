namespace MesseLeads.Mobile.Localization;

/// <summary>
/// Sprache der Oberflaeche. Aufgebaut wie <c>SelfServiceLanguage</c> im
/// Self-Service-Portal: zwei feste Sprachen, <see cref="Choose"/> fuer
/// Oberflaechentexte und <see cref="Localize"/> fuer Stammdaten, bei denen
/// der Server eine englische Fassung pflegt.
/// </summary>
public sealed class AppLanguage
{
    public static readonly AppLanguage German = new("de", "Deutsch");
    public static readonly AppLanguage English = new("en", "English");

    private AppLanguage(string code, string name)
    {
        Code = code;
        Name = name;
    }

    public string Code { get; }

    public string Name { get; }

    public bool IsEnglish => Code == "en";

    /// <summary>Die jeweils andere Sprache - das Ziel des Umschalters.</summary>
    public AppLanguage Alternate => IsEnglish ? German : English;

    public string AlternateCode => Alternate.Code;

    public string AlternateLabel => Choose("Switch to English", "Auf Deutsch wechseln");

    public static AppLanguage For(string? code) =>
        string.Equals(code, "en", StringComparison.OrdinalIgnoreCase) ? English : German;

    public string Choose(string german, string english) => IsEnglish ? english : german;

    /// <summary>
    /// Uebersetzt einen Stammdaten-Text: im Englisch-Modus das gepflegte
    /// englische Feld, sonst das Woerterbuch der Standardeintraege, sonst der
    /// deutsche Text.
    /// </summary>
    public string Localize(string? german, string? english)
    {
        if (!IsEnglish)
        {
            return german ?? "";
        }

        return string.IsNullOrWhiteSpace(english) ? MasterDataLabels.Translate(german ?? "") : english;
    }
}
