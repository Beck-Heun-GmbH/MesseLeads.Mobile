using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

public interface INavigationService
{
    Task GoToHomeAsync();
    Task GoToLoginAsync();
    Task GoToChangePasswordAsync();

    /// <summary>Geteiltes Geraet: PIN fuer dieses Geraet vergeben.</summary>
    Task GoToDevicePinAsync();
    Task GoToTradeFairSelectionAsync();
    Task GoToNewLeadStartAsync();
    Task GoToDraftsAsync();
    Task GoToHistoryAsync();

    /// <summary>
    /// Oeffnet die Lead-Liste, beschraenkt auf die genannten Leads.
    /// </summary>
    /// <param name="caption">Was die Liste gerade zeigt, fuer die Kopfzeile.</param>
    Task GoToHistoryAsync(IReadOnlyList<Guid> localLeadIds, string caption);
    Task GoToSyncAsync();
    Task GoToSettingsAsync();
    Task GoToLeadWizardAsync(Guid? localLeadId = null, LeadStartMode startMode = LeadStartMode.Photo);

    /// <summary>
    /// Ersetzt den offenen Wizard durch einen mit einem anderen Lead.
    /// </summary>
    Task ReplaceLeadWizardAsync(Guid localLeadId);
    Task GoBackAsync();
}
