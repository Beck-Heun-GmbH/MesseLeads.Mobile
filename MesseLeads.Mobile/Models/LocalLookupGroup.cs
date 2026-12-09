using SQLite;

namespace MesseLeads.Mobile.Models;

public sealed class LocalLookupGroup
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public string? TradeFairKey { get; set; }

    [Indexed]
    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    public int SortOrder { get; set; }

    public string? Description { get; set; }

    public string? DescriptionEn { get; set; }

    /// <summary>Im Bereich ist höchstens ein Eintrag wählbar.</summary>
    public bool IsSingleSelection { get; set; }

    /// <summary>
    /// Im Bereich muss etwas angegeben sein: bei <see cref="IsSingleSelection"/>
    /// ein gewählter Eintrag, sonst mindestens ein Eintrag mit Wert. Steht
    /// neben der Pflicht am einzelnen Eintrag, siehe
    /// <see cref="LocalLookupItem.IsRequired"/>, und ist von ihr unabhängig.
    /// </summary>
    public bool IsRequired { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
