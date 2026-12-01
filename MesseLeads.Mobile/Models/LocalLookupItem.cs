using SQLite;

namespace MesseLeads.Mobile.Models;

public sealed class LocalLookupItem
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public string? TradeFairKey { get; set; }

    [Indexed]
    public string Group { get; set; } = "";

    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    public int SortOrder { get; set; }

    public string? Description { get; set; }

    public int FieldType { get; set; }

    /// <summary>
    /// Optionen der Mehrfachauswahl, eine pro Zeile - so wie der Server sie pflegt.
    /// </summary>
    public string? Options { get; set; }

    public string? OptionA { get; set; }

    public string? OptionB { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Zerlegt die gespeicherten Optionen in einzelne Einträge.</summary>
    public static string[] ParseOptions(string? options) =>
        options?.Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

    /// <summary>Fasst Optionen so zusammen, wie sie gespeichert werden.</summary>
    public static string? JoinOptions(IEnumerable<string>? options)
    {
        var cleaned = options?
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToArray() ?? [];

        return cleaned.Length == 0 ? null : string.Join("\n", cleaned);
    }
}
