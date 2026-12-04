using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Beschriftung eines Leads fuer Listen, Meldungen und Rueckfragen.
/// </summary>
/// <remarks>
/// Lag vorher wortgleich in Entwuerfen und Verlauf. Seit auch der
/// Synchronisationslauf seine Fehler benennen muss, waere es die dritte Kopie
/// geworden - und ein Lead hiesse je nach Bildschirm anders.
/// </remarks>
public static class LeadDisplay
{
    public static string BuildTitle(LocalLead lead)
    {
        if (!string.IsNullOrWhiteSpace(lead.Company))
        {
            return lead.Company;
        }

        var name = $"{lead.FirstName} {lead.LastName}".Trim();

        return string.IsNullOrWhiteSpace(name)
            ? LocalizationService.Current.Get("Lead_Unnamed")
            : name;
    }
}
