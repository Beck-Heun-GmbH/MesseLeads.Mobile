using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

public sealed class TradeFairSelection
{
    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    /// <summary>Bezeichnung in der aktiven Sprache.</summary>
    public string DisplayLabel => LocalizationService.Current.Localize(Label, LabelEn);

    public string DisplayName => string.IsNullOrWhiteSpace(Key)
        ? DisplayLabel
        : $"{DisplayLabel} ({Key})";
}
