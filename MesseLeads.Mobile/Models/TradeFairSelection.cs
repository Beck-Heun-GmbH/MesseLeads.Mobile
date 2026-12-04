using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

public sealed class TradeFairSelection
{
    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    /// <summary>Erster Messetag, falls am Server gepflegt.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Letzter Messetag, falls am Server gepflegt.</summary>
    public DateOnly? EndDate { get; set; }

    /// <summary>
    /// Der wievielte Messetag <paramref name="date"/> ist - null, wenn kein
    /// Zeitraum gepflegt ist oder das Datum ausserhalb liegt.
    /// </summary>
    public int? VisitDayNumber(DateOnly date) =>
        TradeFairDay.Number(StartDate, EndDate, date);

    /// <summary>Bezeichnung in der aktiven Sprache.</summary>
    public string DisplayLabel => LocalizationService.Current.Localize(Label, LabelEn);

    public string DisplayName => string.IsNullOrWhiteSpace(Key)
        ? DisplayLabel
        : $"{DisplayLabel} ({Key})";
}
