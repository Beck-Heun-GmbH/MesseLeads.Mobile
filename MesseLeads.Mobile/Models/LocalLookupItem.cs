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

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    public int SortOrder { get; set; }

    public string? Description { get; set; }

    public string? DescriptionEn { get; set; }

    public int FieldType { get; set; }

    /// <summary>
    /// Optionen der Mehrfachauswahl, eine pro Zeile - so wie der Server sie pflegt.
    /// </summary>
    public string? Options { get; set; }

    /// <summary>
    /// Englische Optionen, stellengleich zu <see cref="Options"/>. Leerzeilen
    /// bleiben erhalten, damit die Zuordnung ueber die Position traegt.
    /// </summary>
    public string? OptionsEn { get; set; }

    public string? OptionA { get; set; }

    public string? OptionAEn { get; set; }

    public string? OptionB { get; set; }

    public string? OptionBEn { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Zerlegt die gespeicherten Optionen in einzelne Einträge.</summary>
    public static string[] ParseOptions(string? options) =>
        options?.Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

    /// <summary>
    /// Zerlegt die englischen Optionen und behaelt Leerzeilen, damit Position
    /// fuer Position zur deutschen Liste passt.
    /// </summary>
    public static string[] ParseOptionsKeepEmpty(string? options) =>
        string.IsNullOrEmpty(options)
            ? []
            : options.Split('\n').Select(x => x.Trim()).ToArray();

    /// <summary>Fasst die englischen Optionen zusammen, Leerzeilen inbegriffen.</summary>
    public static string? JoinOptionsKeepEmpty(IEnumerable<string>? options)
    {
        var lines = options?.Select(x => x?.Trim() ?? "").ToArray() ?? [];

        return lines.All(string.IsNullOrEmpty) ? null : string.Join('\n', lines);
    }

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
