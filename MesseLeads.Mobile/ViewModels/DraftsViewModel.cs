using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

public partial class DraftsViewModel : BaseViewModel
{
    private readonly LocalLeadService _localLeadService;
    private readonly LocalLeadImageService _imageService;
    private readonly LeadSyncService _leadSyncService;
    private readonly INavigationService _navigationService;

    /// <summary>
    /// Tastpause, bevor die Suche die Liste neu aufbaut.
    /// </summary>
    /// <remarks>
    /// Jeder Durchlauf leert die Gruppen und legt sie neu an, wodurch sich
    /// die Liste vollstaendig zurueckstellt. Ohne Pause passiert das bei einem
    /// getippten Firmennamen acht- bis zehnmal hintereinander. Die Spanne ist
    /// lang genug, um einen Tippvorgang zu einem einzigen Aufbau zu buendeln,
    /// und kurz genug, um beim Tippen nicht als Verzoegerung aufzufallen.
    /// </remarks>
    private static readonly TimeSpan FilterDelay = TimeSpan.FromMilliseconds(150);

    private readonly List<DraftListItem> _allDrafts = [];

    private CancellationTokenSource? _filterCts;

    /// <summary>
    /// Die Entwuerfe nach Dringlichkeit gebuendelt.
    /// </summary>
    /// <remarks>
    /// Eine rein chronologische Liste beantwortet die Frage nicht, die man
    /// abends stellt: Was muss ich noch anfassen? Fehlgeschlagene zuerst, dann
    /// die unfertigen, zuletzt das, was ohnehin von allein rausgeht.
    /// </remarks>
    public ObservableCollection<DraftGroup> Groups { get; } = [];

    [ObservableProperty]
    private bool hasDrafts;

    [ObservableProperty]
    private string emptyText = "";

    [ObservableProperty]
    private string statusMessage = "";

    [ObservableProperty]
    private bool hasStatusMessage;

    [ObservableProperty]
    private string searchText = "";

    [ObservableProperty]
    private bool showSearch;

    [ObservableProperty]
    private string summaryText = "";

    public DraftsViewModel(
        LocalLeadService localLeadService,
        LocalLeadImageService imageService,
        LeadSyncService leadSyncService,
        INavigationService navigationService)
    {
        _localLeadService = localLeadService;
        _imageService = imageService;
        _leadSyncService = leadSyncService;
        _navigationService = navigationService;

        EmptyText = Texts.Get("Drafts_Empty");
        Title = Texts.Get("Drafts_Title");
    }

    public async Task LoadAsync()
    {
        IsBusy = true;

        try
        {
            _allDrafts.Clear();

            var leads = await _localLeadService.GetDraftsAsync();
            var previews = await _imageService.GetPreviewPathsAsync(
                leads.Select(x => x.LocalId).ToList());

            foreach (var lead in leads.OrderByDescending(x => x.UpdatedUtc))
            {
                var hasError = !string.IsNullOrWhiteSpace(lead.LastSyncError);
                var completeness = LeadCompleteness.Evaluate(lead);
                previews.TryGetValue(lead.LocalId, out var imagePath);

                _allDrafts.Add(new DraftListItem
                {
                    LocalId = lead.LocalId,
                    Title = LeadDisplay.BuildTitle(lead),
                    Subtitle = BuildSubtitle(lead),
                    StatusText = BuildStatusText(lead.SyncStatus),
                    UpdatedText = Texts.Format(
                        "Drafts_ChangedFormat",
                        lead.UpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
                    HasError = hasError,
                    ErrorText = hasError ? BuildErrorText(lead) : "",
                    CanRetry = lead.SyncStatus is "PendingUpload" or "PendingUpdate",
                    IsUnfinished = lead.SyncStatus == "Draft",
                    ImagePath = imagePath,
                    HasImage = imagePath is not null,
                    IsComplete = completeness.IsComplete,
                    CompletenessText = completeness.Text(Texts.Language),
                    SearchIndex = BuildSearchIndex(lead)
                });
            }

            ShowSearch = _allDrafts.Count > 1;
            SummaryText = BuildSummaryText();

            ApplyFilter();
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        _filterCts?.Cancel();
        _filterCts?.Dispose();
        _filterCts = new CancellationTokenSource();

        _ = ApplyFilterDelayedAsync(_filterCts.Token);
    }

    /// <remarks>
    /// Der Aufruf kommt aus dem Setter der gebundenen Eigenschaft, also vom
    /// Hauptthread. Weil hier nichts weggeschaltet wird, kehrt die Fortsetzung
    /// nach der Pause dorthin zurueck und darf die gebundenen Sammlungen
    /// anfassen.
    /// </remarks>
    private async Task ApplyFilterDelayedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(FilterDelay, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Es wurde weitergetippt - der naechste Anlauf uebernimmt.
            return;
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var term = SearchText?.Trim().ToLowerInvariant() ?? "";

        var matching = term.Length == 0
            ? _allDrafts
            : _allDrafts.Where(x => x.Matches(term)).ToList();

        Groups.Clear();

        AddGroup(Texts.Get("Drafts_GroupFailed"), matching.Where(x => x.HasError));
        AddGroup(Texts.Get("Drafts_GroupUnfinished"), matching.Where(x => !x.HasError && x.IsUnfinished));
        AddGroup(Texts.Get("Drafts_GroupPending"), matching.Where(x => !x.HasError && !x.IsUnfinished));

        HasDrafts = Groups.Count > 0;

        EmptyText = _allDrafts.Count == 0
            ? Texts.Get("Drafts_Empty")
            : Texts.Format("Drafts_NoMatchFormat", SearchText?.Trim());
    }

    private void AddGroup(string name, IEnumerable<DraftListItem> items)
    {
        var list = items.ToList();

        if (list.Count == 0)
        {
            return;
        }

        Groups.Add(new DraftGroup(name, list));
    }

    private string BuildSummaryText()
    {
        if (_allDrafts.Count == 0)
        {
            return "";
        }

        var parts = new List<string>
        {
            _allDrafts.Count == 1
                ? Texts.Get("Drafts_CountOne")
                : Texts.Format("Drafts_CountFormat", _allDrafts.Count)
        };
        var failed = _allDrafts.Count(x => x.HasError);
        var incomplete = _allDrafts.Count(x => !x.IsComplete);

        if (failed > 0)
        {
            parts.Add(Texts.Format("Drafts_FailedCountFormat", failed));
        }

        if (incomplete > 0)
        {
            parts.Add(Texts.Format("Drafts_IncompleteCountFormat", incomplete));
        }

        return string.Join(" · ", parts);
    }

    [RelayCommand]
    private async Task OpenAsync(DraftListItem? item)
    {
        if (item is null)
        {
            return;
        }

        await _navigationService.GoToLeadWizardAsync(item.LocalId);
    }

    /// <summary>
    /// Laedt genau diesen Lead erneut hoch.
    /// </summary>
    /// <remarks>
    /// Bewusst nicht der komplette Lauf: Wer hier tippt, will wissen, ob es
    /// bei diesem einen Lead geklappt hat - und nicht nebenbei jeden anderen
    /// offenen Lead mit losschicken.
    /// </remarks>
    [RelayCommand]
    private async Task RetryAsync(DraftListItem? item)
    {
        if (item is null || IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            HasStatusMessage = true;
            StatusMessage = Texts.Format("Drafts_UploadingFormat", item.Title);

            var result = await _leadSyncService.SyncLeadAsync(item.LocalId);

            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            StatusMessage = Texts.Format("Common_ErrorFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }

        await LoadAsync();
    }

    /// <remarks>
    /// Der Knopf sitzt in der Liste direkt neben "Öffnen". Ohne Rueckfrage
    /// kostet ein Fehlgriff den Messekontakt samt Foto - der Entwurf ist
    /// nirgends sonst gespeichert.
    /// </remarks>
    [RelayCommand]
    private async Task DeleteAsync(DraftListItem? item)
    {
        if (item is null)
        {
            return;
        }

        var lead = await _localLeadService.GetAsync(item.LocalId);

        if (lead is null)
        {
            return;
        }

        var confirmed = await Shell.Current.DisplayAlertAsync(
            Texts.Get("Drafts_DeleteTitle"),
            Texts.Format("Drafts_DeleteQuestionFormat", item.Title),
            Texts.Get("Common_Delete"),
            Texts.Get("Common_Cancel"));

        if (!confirmed)
        {
            return;
        }

        await _localLeadService.DeleteAsync(lead);
        await LoadAsync();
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

        return parts.Count == 0 ? Texts.Get("Lead_NoContactData") : string.Join(" · ", parts);
    }

    private static string BuildSearchIndex(LocalLead lead)
    {
        var parts = new[]
        {
            lead.Company, lead.FirstName, lead.LastName, lead.JobTitle,
            lead.Email, lead.Phone, lead.Mobile, lead.City, lead.Notes
        };

        return string.Join(
            " ",
            parts.Where(x => !string.IsNullOrWhiteSpace(x))).ToLowerInvariant();
    }

    private static string BuildErrorText(LocalLead lead)
    {
        var error = lead.LastSyncError?.ReplaceLineEndings(" ").Trim() ?? "";

        if (error.Length > 180)
        {
            error = error[..180] + "...";
        }

        var suffix = new List<string>();

        if (lead.SyncRetryCount > 1)
        {
            suffix.Add(Texts.Format("Drafts_RetryCountFormat", lead.SyncRetryCount));
        }

        // Sonst sieht es aus, als passiere nichts mehr - dabei wartet der Lead
        // nur seine Sperrzeit ab und geht danach von allein raus.
        if (lead.NextRetryUtc is { } nextRetry && nextRetry > DateTime.UtcNow)
        {
            suffix.Add(Texts.Format(
                "Drafts_NextRetryFormat",
                nextRetry.ToLocalTime().ToString("HH:mm")));
        }

        return suffix.Count == 0
            ? error
            : $"{error} ({string.Join(", ", suffix)})";
    }

    private static string BuildStatusText(string status)
    {
        return status switch
        {
            "Draft" => Texts.Get("Drafts_StatusDraft"),
            "PendingUpload" => Texts.Get("Drafts_StatusPendingUpload"),
            "PendingUpdate" => Texts.Get("Drafts_StatusPendingUpdate"),
            _ => status
        };
    }
}

public sealed class DraftGroup : List<DraftListItem>
{
    public DraftGroup(string name, IEnumerable<DraftListItem> items)
        : base(items)
    {
        Name = name;
    }

    public string Name { get; }

    public string CountText => Count == 1
        ? LocalizationService.Current.Get("Lead_CountOne")
        : LocalizationService.Current.Format("Lead_CountFormat", Count);
}
