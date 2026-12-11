using System.ComponentModel;
using System.Globalization;

namespace MesseLeads.Mobile.Localization;

/// <summary>
/// Haelt die gewaehlte Sprache, merkt sie auf dem Geraet und liefert die
/// Oberflaechentexte. Die Bindungen in XAML haengen am Indexer, deshalb
/// genuegt beim Umschalten eine Meldung auf "Item[]", damit jede sichtbare
/// Beschriftung sofort wechselt.
/// </summary>
public sealed partial class LocalizationService : INotifyPropertyChanged
{
    internal const string PreferenceKey = "app_language";

    /// <summary>
    /// Statisch erreichbar, weil die XAML-Erweiterung keine Abhaengigkeiten
    /// einsammeln kann. In der Dienstsammlung liegt dieselbe Instanz.
    /// </summary>
    public static LocalizationService Current { get; } = new();

    private LocalizationService()
    {
        // Eine eigene Wahl gilt immer. Ohne sie folgt die App der
        // Geraetesprache - gemerkt wird das nicht, damit sie einem spaeteren
        // Wechsel der Geraetesprache weiter folgt.
        var stored = ReadStoredLanguage();
        Language = stored is null
            ? AppLanguage.ForDevice(ReadDeviceLanguage())
            : AppLanguage.For(stored);
        ApplyCulture();
    }

    private static partial string? ReadStoredLanguage();

    /// <summary>Bevorzugte Sprache des Geraets, etwa "de-DE"; vor ApplyCulture gelesen.</summary>
    private static partial string? ReadDeviceLanguage();

    private static partial void StoreLanguage(string code);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gemeldet, nachdem die Sprache gewechselt wurde.</summary>
    public event EventHandler? LanguageChanged;

    public AppLanguage Language { get; private set; }

    public bool IsEnglish => Language.IsEnglish;

    public bool IsGerman => !Language.IsEnglish;

    /// <summary>Beschriftung des Umschalters, also die jeweils andere Sprache.</summary>
    public string AlternateLabel => Language.AlternateLabel;

    /// <summary>Bindungspunkt fuer XAML: <c>{loc:Tr Schluessel}</c>.</summary>
    public string this[string key] => Get(key);

    public string Get(string key) => AppTexts.Get(Language, key);

    public string Format(string key, params object?[] arguments) =>
        AppTexts.Format(Language, key, arguments);

    /// <summary>Stammdaten-Text in der aktiven Sprache.</summary>
    public string Localize(string? german, string? english) => Language.Localize(german, english);

    public void Set(AppLanguage language)
    {
        if (language.Code == Language.Code)
        {
            return;
        }

        Language = language;
        StoreLanguage(language.Code);
        ApplyCulture();

        // Leerer Name heisst "alles hat sich geaendert" und wird von jeder
        // Bindung ausgewertet. Vorher stand hier "Item[]": die Bindungen aus
        // {loc:Tr} zeigen auf einen einzelnen Schluessel (Pfad "[Login_Submit]")
        // und haben darauf nicht reagiert - die Texte blieben stehen, bis die
        // Seite neu aufgebaut wurde.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle() => Set(Language.Alternate);

    /// <summary>
    /// Nur die Oberflaechensprache wird umgestellt. Zahlen- und Datumsformate
    /// bleiben bei der Geraeteeinstellung, damit gespeicherte Werte und
    /// Serverantworten unveraendert gelesen und geschrieben werden.
    /// </summary>
    private void ApplyCulture()
    {
        var culture = new CultureInfo(Language.IsEnglish ? "en-GB" : "de-DE");

        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
