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

    /// <summary>
    /// Erster Messetag - nur bei Eintraegen der Gruppe "TradeFair".
    /// Als <see cref="DateTime"/> abgelegt, weil sqlite-net kein
    /// <see cref="DateOnly"/> speichern kann; genutzt wird nur der Datumsteil.
    /// </summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Letzter Messetag, siehe <see cref="StartDate"/>.</summary>
    public DateTime? EndDate { get; set; }

    public string? Description { get; set; }

    public string? DescriptionEn { get; set; }

    public int FieldType { get; set; }

    /// <summary>
    /// Der Eintrag muss ausgefüllt sein - je nach <see cref="FieldType"/>
    /// gewählt, mit einer Option versehen oder beschriftet. In Bereichen mit
    /// Einzelauswahl steht die Pflicht am Bereich und dieses Feld bleibt
    /// unbeachtet, genau wie der Feldtyp.
    /// </summary>
    public bool IsRequired { get; set; }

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

    /// <summary>Datumsteil eines gespeicherten Messe-Datums.</summary>
    public static DateOnly? ToDateOnly(DateTime? value) =>
        value is { } date ? DateOnly.FromDateTime(date) : null;

    /// <summary>Messe-Datum so, wie es gespeichert wird.</summary>
    public static DateTime? ToStoredDate(DateOnly? value) =>
        value is { } date ? date.ToDateTime(TimeOnly.MinValue) : null;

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
