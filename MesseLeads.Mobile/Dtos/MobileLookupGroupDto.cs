namespace MesseLeads.Mobile.Dtos;

public sealed class MobileLookupGroupDto
{
    public string? TradeFairKey { get; set; }

    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    public int SortOrder { get; set; }

    public string? Description { get; set; }

    /// <summary>Englische Beschreibung, falls am Server gepflegt.</summary>
    public string? DescriptionEn { get; set; }

    /// <summary>Im Bereich ist höchstens ein Eintrag wählbar.</summary>
    public bool IsSingleSelection { get; set; }

    /// <summary>Im Bereich muss etwas gewählt sein (nur bei Einzelauswahl).</summary>
    public bool IsRequired { get; set; }
}
