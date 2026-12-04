using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

public partial class HistoryViewModel : BaseViewModel
{
    private readonly LocalLeadService _localLeadService;
    private readonly INavigationService _navigationService;

    public ObservableCollection<DraftListItem> Leads { get; } = [];

    [ObservableProperty]
    private bool hasLeads;

    [ObservableProperty]
    private string emptyText = "";

    public HistoryViewModel(
        LocalLeadService localLeadService,
        INavigationService navigationService)
    {
        _localLeadService = localLeadService;
        _navigationService = navigationService;

        EmptyText = Texts.Get("History_Empty");
        Title = Texts.Get("History_Title");
    }

    public async Task LoadAsync()
    {
        IsBusy = true;

        try
        {
            Leads.Clear();

            var leads = await _localLeadService.GetHistoryAsync();

            foreach (var lead in leads)
            {
                Leads.Add(new DraftListItem
                {
                    LocalId = lead.LocalId,
                    Title = LeadDisplay.BuildTitle(lead),
                    Subtitle = BuildSubtitle(lead),
                    StatusText = BuildStatusText(lead.SyncStatus),
                    UpdatedText = BuildSyncText(lead)
                });
            }

            HasLeads = Leads.Count > 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenAsync(DraftListItem? item)
    {
        if (item is null)
        {
            return;
        }

        await _navigationService.GoToLeadWizardAsync(item.LocalId, LeadStartMode.Manual);
    }

    private static string BuildSubtitle(LocalLead lead)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(lead.FirstName) || !string.IsNullOrWhiteSpace(lead.LastName))
        {
            parts.Add($"{lead.FirstName} {lead.LastName}".Trim());
        }

        if (!string.IsNullOrWhiteSpace(lead.Email))
        {
            parts.Add(lead.Email);
        }

        if (!string.IsNullOrWhiteSpace(lead.TradeFair))
        {
            parts.Add(lead.TradeFair);
        }

        return parts.Count == 0 ? Texts.Get("Lead_NoContactDataShort") : string.Join(" · ", parts);
    }

    private static string BuildStatusText(string status)
    {
        return status switch
        {
            "PendingUpdate" => Texts.Get("History_StatusPendingUpdate"),
            "Synced" => Texts.Get("History_StatusSynced"),
            _ => status
        };
    }

    private static string BuildSyncText(LocalLead lead)
    {
        if (lead.SyncStatus == "PendingUpdate")
        {
            return Texts.Format(
                "Drafts_ChangedFormat",
                lead.UpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
        }

        return lead.LastSyncedUtc is null
            ? Texts.Format(
                "History_CapturedFormat",
                lead.CreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"))
            : Texts.Format(
                "History_UploadedFormat",
                lead.LastSyncedUtc.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
    }
}
