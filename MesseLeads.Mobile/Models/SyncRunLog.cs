namespace MesseLeads.Mobile.Models;

/// <summary>
/// Regeln fuer den Synchronisationsverlauf: was hineingehoert und wie die
/// betroffenen Leads am Eintrag haengen.
/// </summary>
/// <remarks>
/// Bewusst ohne MAUI- und Datenbankbezug, damit die Regeln fuer sich
/// geprueft werden koennen.
/// </remarks>
public static class SyncRunLog
{
    /// <summary>Trennzeichen der Lead-Kennungen eines Eintrags.</summary>
    private const char Separator = ';';

    /// <summary>
    /// Ob ein Lauf einen Verlaufseintrag verdient.
    /// </summary>
    /// <remarks>
    /// Der Verlauf soll festhalten, was passiert ist. Ein geglueckter Lauf,
    /// der nichts uebertragen hat, ist kein Ereignis - mit der automatischen
    /// Synchronisation kommen davon taeglich mehrere zusammen, und zwischen
    /// lauter "Leads: 0/0" findet niemand mehr den Lauf, der etwas
    /// transportiert hat.
    ///
    /// Gescheiterte Laeufe bleiben immer sichtbar, auch wenn sie nichts
    /// uebertragen haben: Genau diese Eintraege braucht man, um einem
    /// Funkloch oder einer abgelaufenen Anmeldung auf die Spur zu kommen.
    ///
    /// Die Stammdaten spielen hier keine Rolle - sie laufen ueber
    /// <c>LookupSyncService</c> und schreiben keinen Verlaufseintrag.
    /// </remarks>
    public static bool ShouldRecord(
        bool success,
        int leadSynced,
        int imageSynced,
        int leadFailed,
        int imageFailed)
    {
        if (!success || leadFailed > 0 || imageFailed > 0)
        {
            return true;
        }

        return leadSynced > 0 || imageSynced > 0;
    }

    /// <summary>
    /// Fasst die lokalen Kennungen der beteiligten Leads zu einem Feldwert
    /// zusammen.
    /// </summary>
    public static string FormatLeadIds(IEnumerable<Guid> leadLocalIds)
    {
        return string.Join(Separator, leadLocalIds.Distinct().Select(x => x.ToString("D")));
    }

    /// <summary>
    /// Liest die Kennungen eines Verlaufseintrags zurueck. Eintraege aus der
    /// Zeit vor diesem Feld liefern eine leere Liste.
    /// </summary>
    public static IReadOnlyList<Guid> ParseLeadIds(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return [];
        }

        var ids = new List<Guid>();

        foreach (var part in stored.Split(Separator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (Guid.TryParse(part.Trim(), out var id) && !ids.Contains(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }
}
