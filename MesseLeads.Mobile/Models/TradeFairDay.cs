namespace MesseLeads.Mobile.Models;

/// <summary>
/// Bestimmt den Messetag eines Leads aus dem Zeitraum seiner Messe.
/// </summary>
/// <remarks>
/// Bewusst ohne Abhaengigkeiten, damit die Rechnung testbar bleibt.
/// </remarks>
public static class TradeFairDay
{
    /// <summary>
    /// Der wievielte Messetag <paramref name="date"/> ist - 1 = erster
    /// Messetag. null, wenn kein Zeitraum gepflegt ist, der Zeitraum
    /// unplausibel ist oder das Datum ausserhalb liegt.
    /// </summary>
    public static int? Number(DateOnly? startDate, DateOnly? endDate, DateOnly date)
    {
        if (startDate is not { } start)
        {
            return null;
        }

        // Eintaegige Messen duerfen ohne Enddatum gepflegt sein.
        var end = endDate ?? start;

        if (end < start || date < start || date > end)
        {
            return null;
        }

        return date.DayNumber - start.DayNumber + 1;
    }
}
