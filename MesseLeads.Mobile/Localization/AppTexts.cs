using System.Globalization;

namespace MesseLeads.Mobile.Localization;

/// <summary>
/// Alle Oberflaechentexte der App, deutsch und englisch nebeneinander.
/// Die Teiltabellen liegen nach Bereichen getrennt in den Dateien
/// <c>AppTexts.*.cs</c>; hier werden sie zu einer Tabelle zusammengefasst.
/// </summary>
public static partial class AppTexts
{
    private static IReadOnlyDictionary<string, (string De, string En)>? all;

    /// <summary>
    /// Erst beim ersten Zugriff zusammengesetzt. Die Teiltabellen liegen in
    /// anderen Dateien derselben Klasse; die Reihenfolge der statischen
    /// Initialisierer ueber Teildateien hinweg ist nicht zugesichert, eine
    /// direkte Initialisierung koennte also leere Tabellen einsammeln.
    /// </summary>
    public static IReadOnlyDictionary<string, (string De, string En)> All =>
        all ??= Merge(
            Common,
            Login,
            Home,
            Leads,
            Wizard,
            Sync,
            Settings);

    /// <summary>Text in der angegebenen Sprache, sonst der Schluessel selbst.</summary>
    public static string Get(AppLanguage language, string key) =>
        All.TryGetValue(key, out var text) ? language.Choose(text.De, text.En) : key;

    public static string Format(AppLanguage language, string key, params object?[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, Get(language, key), arguments);

    private static Dictionary<string, (string De, string En)> Merge(
        params Dictionary<string, (string De, string En)>[] tables)
    {
        var merged = new Dictionary<string, (string De, string En)>(StringComparer.Ordinal);

        foreach (var table in tables)
        {
            foreach (var entry in table)
            {
                merged[entry.Key] = entry.Value;
            }
        }

        return merged;
    }
}
