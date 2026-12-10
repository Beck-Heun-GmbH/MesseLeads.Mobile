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

    /// <summary>
    /// Ob ein Lead vom <paramref name="date"/> zu dieser Messe gehoeren kann.
    /// </summary>
    /// <remarks>
    /// Ohne gepflegten Zeitraum laesst sich das nicht entscheiden; dann gilt
    /// die Messe als passend, wie bisher.
    /// </remarks>
    public bool CanContain(DateOnly date) =>
        StartDate is null && EndDate is null ||
        VisitDayNumber(date) is not null;

    /// <summary>Bezeichnung in der aktiven Sprache.</summary>
    public string DisplayLabel => LocalizationService.Current.Localize(Label, LabelEn);

    public string DisplayName => string.IsNullOrWhiteSpace(Key)
        ? DisplayLabel
        : $"{DisplayLabel} ({Key})";
}
