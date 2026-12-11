namespace MesseLeads.Mobile.Dtos;

public sealed class MobileLookupItemDto
{
    public string? TradeFairKey { get; set; }

    public string Group { get; set; } = "";

    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Erster Messetag - nur bei Eintraegen der Gruppe "TradeFair".</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Letzter Messetag - nur bei Eintraegen der Gruppe "TradeFair".</summary>
    public DateOnly? EndDate { get; set; }

    public string? Description { get; set; }

    /// <summary>Englische Beschreibung, falls am Server gepflegt.</summary>
    public string? DescriptionEn { get; set; }

    public int FieldType { get; set; }

    /// <summary>Der Eintrag muss ausgefüllt sein (nur ausserhalb der Einzelauswahl).</summary>
    public bool IsRequired { get; set; }

    /// <summary>Frei definierbare Optionen der Mehrfachauswahl (FieldType 0).</summary>
    public string[] Options { get; set; } = [];

    /// <summary>Englische Optionen, stellengleich zu <see cref="Options"/>.</summary>
    public string[] OptionsEn { get; set; } = [];

    public string? OptionA { get; set; }

    public string? OptionAEn { get; set; }

    public string? OptionB { get; set; }

    public string? OptionBEn { get; set; }
}
