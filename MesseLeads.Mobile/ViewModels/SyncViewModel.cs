using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

public partial class SyncViewModel : BaseViewModel
{
    private readonly LocalLeadService _localLeadService;
    private readonly LeadSyncService _leadSyncService;
    private readonly SyncHistoryService _syncHistoryService;
    private readonly INavigationService _navigationService;

    private CancellationTokenSource? _syncCts;

    [ObservableProperty]
    private string pendingText = "";

    [ObservableProperty]
    private string resultText = "";

    [ObservableProperty]
    private bool hasResult;

    [ObservableProperty]
    private string progressText = "";

    [ObservableProperty]
    private double progressFraction;

    [ObservableProperty]
    private bool showProgressBar;

    [ObservableProperty]
    private bool isCancelling;

    [ObservableProperty]
    private bool hasHistory;

    [ObservableProperty]
    private bool hasNoHistory = true;

    [ObservableProperty]
    private bool hasErrors;

    public ObservableCollection<SyncHistoryListItem> History { get; } = [];

    public ObservableCollection<SyncErrorListItem> Errors { get; } = [];

    public SyncViewModel(
        LocalLeadService localLeadService,
        LeadSyncService leadSyncService,
        SyncHistoryService syncHistoryService,
        INavigationService navigationService)
    {
        _localLeadService = localLeadService;
        _leadSyncService = leadSyncService;
        _syncHistoryService = syncHistoryService;
        _navigationService = navigationService;

        PendingText = Texts.Get("Common_Loading");
        Title = Texts.Get("Sync_Title");
    }

    public async Task LoadAsync()
    {
        var pending = await _localLeadService.CountPendingAsync();

        PendingText = pending.HasAny
            ? Texts.Format("Sync_PendingFormat", pending.Describe(Texts.Language))
            : Texts.Get("Sync_NothingPending");

        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task SyncAsync()
    {
        if (IsBusy)
        {
            return;
        }

        _syncCts?.Dispose();
        _syncCts = new CancellationTokenSource();

        try
        {
            IsBusy = true;
            IsCancelling = false;
            HasResult = false;
            ResultText = "";
            Errors.Clear();
            HasErrors = false;
            ProgressFraction = 0d;
            ShowProgressBar = false;
            ProgressText = Texts.Get("Sync_Preparing");

            // Auf dem UI-Thread erzeugt, deshalb kommen die Meldungen auch dort
            // an und duerfen direkt in die gebundenen Eigenschaften schreiben.
            var progress = new Progress<LeadSyncProgress>(OnProgress);

            var result = await _leadSyncService.SyncPendingAsync(
                LeadSyncTrigger.Manual,
                progress,
                cancellationToken: _syncCts.Token);

            ResultText = result.Message;
            HasResult = true;
            ShowErrors(result.Errors);

            await LoadAsync();
        }
        catch (Exception ex)
        {
            ResultText = Texts.Format("Common_ErrorFormat", ex.Message);
            HasResult = true;
        }
        finally
        {
            IsBusy = false;
            IsCancelling = false;
            ShowProgressBar = false;
            ProgressText = "";
        }
    }

    /// <summary>
    /// Bricht den laufenden Durchgang ab.
    /// </summary>
    /// <remarks>
    /// Beendet auch den Aufruf, der gerade unterwegs ist - sonst haette der
    /// Knopf bei genau dem Problem keine Wirkung, wegen dem man ihn drueckt:
    /// einer Leitung, die nicht antwortet. Ein dabei abgeschnittener Lead kann
    /// den Server erreicht haben, ohne dass die App die Server-Kennung
    /// mitbekommt. Er geht beim naechsten Lauf erneut raus und landet dort
    /// ueber seine <c>MobileLocalId</c> auf demselben Datensatz.
    /// </remarks>
    [RelayCommand]
    private void Cancel()
    {
        if (_syncCts is null || _syncCts.IsCancellationRequested)
        {
            return;
        }

        IsCancelling = true;
        ProgressText = Texts.Get("Sync_Cancelling");
        _syncCts.Cancel();
    }

    [RelayCommand]
    private async Task OpenLeadAsync(SyncErrorListItem? item)
    {
        if (item?.LeadLocalId is null)
        {
            return;
        }

        await _navigationService.GoToLeadWizardAsync(item.LeadLocalId.Value, LeadStartMode.Manual);
    }

    /// <summary>
    /// Fuehrt von einem Verlaufseintrag zu den Leads, um die es ging.
    /// </summary>
    /// <remarks>
    /// Ein Lauf kann einen Lead betreffen oder zwanzig. Bei genau einem geht
    /// es direkt in den Lead, sonst in die Lead-Liste, beschraenkt auf die
    /// Leads dieses Laufs - eine Liste, in der man den gesuchten selbst
    /// findet, statt einer Schaltflaeche, die irgendeinen davon oeffnet.
    ///
    /// Eintraege aus der Zeit vor dem Feld <c>LeadLocalIds</c> fuehren
    /// nirgendwohin; sie sind deshalb auch nicht als anwaehlbar ausgewiesen.
    /// </remarks>
    [RelayCommand]
    private async Task OpenHistoryEntryAsync(SyncHistoryListItem? item)
    {
        if (item is null || item.LeadLocalIds.Count == 0)
        {
            return;
        }

        if (item.LeadLocalIds.Count == 1)
        {
            await _navigationService.GoToLeadWizardAsync(item.LeadLocalIds[0], LeadStartMode.Manual);
            return;
        }

        await _navigationService.GoToHistoryAsync(
            item.LeadLocalIds,
            Texts.Format("History_FilterFormat", item.StartedText));
    }

    private void OnProgress(LeadSyncProgress progress)
    {
        if (IsCancelling)
        {
            return;
        }

        ProgressText = progress.Text;
        ProgressFraction = progress.Fraction;
        ShowProgressBar = progress.Total > 0;
    }

    private void ShowErrors(IReadOnlyList<LeadSyncError> errors)
    {
        Errors.Clear();

        // Mehr als eine Handvoll liest ohnehin niemand durch; was dauerhaft
        // offen ist, steht am Entwurf selbst.
        foreach (var error in errors.Take(10))
        {
            Errors.Add(new SyncErrorListItem
            {
                LeadLocalId = error.LeadLocalId,
                Title = error.Title,
                Message = error.Message,
                CanOpen = error.LeadLocalId is not null
            });
        }

        HasErrors = Errors.Count > 0;
    }

    private async Task LoadHistoryAsync()
    {
        History.Clear();

        var entries = await _syncHistoryService.GetRecentAsync();

        foreach (var entry in entries)
        {
            History.Add(SyncHistoryListItem.From(entry));
        }

        HasHistory = History.Count > 0;
        HasNoHistory = !HasHistory;
    }
}

public sealed class SyncErrorListItem
{
    public required Guid? LeadLocalId { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    public required bool CanOpen { get; init; }
}

public sealed class SyncHistoryListItem
{
    public required string StatusText { get; init; }
    public required string TriggerText { get; init; }
    public required string TimeText { get; init; }
    public required string DetailText { get; init; }
    public required string Message { get; init; }

    /// <summary>Der Startzeitpunkt allein, ohne die Dauer.</summary>
    public required string StartedText { get; init; }

    /// <summary>Die Leads, um die es in diesem Lauf ging.</summary>
    public required IReadOnlyList<Guid> LeadLocalIds { get; init; }

    public bool CanOpen => LeadLocalIds.Count > 0;

    /// <summary>Was ein Tippen bewirkt - oder leer, wenn nichts.</summary>
    public string OpenHintText { get; init; } = "";

    /// <summary>
    /// Steuert die Einfaerbung der Karte.
    /// </summary>
    /// <remarks>
    /// Die Farben selbst stehen in der XAML, weil sie je nach Hell- und
    /// Dunkelmodus verschieden ausfallen muessen. Hier festgelegt, blieben sie
    /// beim Wechsel des Systemdesigns stehen - im Dunkelmodus stand weisse
    /// Schrift auf hellgruenem Grund.
    /// </remarks>
    public required bool IsSuccess { get; init; }

    public static SyncHistoryListItem From(LocalSyncHistory entry)
    {
        var localStarted = entry.StartedUtc.ToLocalTime();
        var duration = entry.FinishedUtc - entry.StartedUtc;
        var texts = LocalizationService.Current;

        var durationText = duration.TotalSeconds < 1
            ? texts.Get("Sync_DurationUnderOneSecond")
            : texts.Format("Sync_DurationSecondsFormat", duration.TotalSeconds.ToString("0"));

        var detailParts = new List<string>
        {
            texts.Format("Sync_LeadsFormat", entry.LeadSynced, entry.LeadTotal),
            texts.Format("Sync_ImagesFormat", entry.ImageSynced)
        };

        if (entry.LeadFailed > 0 || entry.ImageFailed > 0)
        {
            detailParts.Add(texts.Format("Sync_FailedFormat", entry.LeadFailed + entry.ImageFailed));
        }

        var leadLocalIds = SyncRunLog.ParseLeadIds(entry.LeadLocalIds);

        return new SyncHistoryListItem
        {
            StatusText = texts.Get(entry.Success ? "Common_Success" : "Common_Error"),
            TriggerText = LeadSyncTrigger.Describe(entry.Trigger),
            TimeText = $"{localStarted:dd.MM.yyyy HH:mm} · {durationText}",
            StartedText = $"{localStarted:dd.MM.yyyy HH:mm}",
            DetailText = string.Join(" · ", detailParts),
            Message = entry.Message,
            IsSuccess = entry.Success,
            LeadLocalIds = leadLocalIds,
            OpenHintText = leadLocalIds.Count switch
            {
                0 => "",
                1 => texts.Get("Sync_HistoryTapToOpenLead"),
                _ => texts.Format("Sync_HistoryTapToOpenLeadsFormat", leadLocalIds.Count)
            }
        };
    }
}
