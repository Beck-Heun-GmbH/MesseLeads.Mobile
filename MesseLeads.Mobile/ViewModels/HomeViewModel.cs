using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.ViewModels;

public partial class HomeViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly LocalLeadService _localLeadService;
    private readonly LeadSyncService _leadSyncService;
    private readonly AuthSessionService _authSessionService;
    private readonly TradeFairSelectionService _tradeFairSelectionService;

    [ObservableProperty]
    private string displayName = "";

    [ObservableProperty]
    private string syncStatusText = "";

    [ObservableProperty]
    private string pendingUploadsText = "";

    [ObservableProperty]
    private string draftsText = "";

    [ObservableProperty]
    private string lastSyncText = "";

    [ObservableProperty]
    private string syncButtonText = "";

    [ObservableProperty]
    private string tradeFairHeaderText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLocalDataWarning))]
    private bool showForeignPendingWarning;

    [ObservableProperty]
    private string foreignPendingText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLocalDataWarning))]
    private bool showUnassignedDataWarning;

    public bool ShowLocalDataWarning => ShowForeignPendingWarning || ShowUnassignedDataWarning;

    /// <summary>Geteiltes Geraet: Abmelden steht direkt auf der Startseite.</summary>
    [ObservableProperty]
    private bool isSharedDevice;

    [ObservableProperty]
    private bool showSaveBanner;

    [ObservableProperty]
    private bool showSaveBannerSynced;

    [ObservableProperty]
    private bool showSaveBannerLocalOnly;

    [ObservableProperty]
    private bool showSaveBannerSyncing;

    [ObservableProperty]
    private string saveBannerTitle = "";

    [ObservableProperty]
    private string saveBannerMessage = "";

    private CancellationTokenSource? _saveBannerCts;

    [ObservableProperty]
    private int leadsToday;

    [ObservableProperty]
    private int leadsAtTradeFair;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DraftsTileDescription))]
    private int openDrafts;

    /// <summary>Was ein Bildschirmleser zur Kachel der Entwuerfe vorliest.</summary>
    public string DraftsTileDescription => Texts.Format("A11y_DraftsFormat", OpenDrafts);

    [ObservableProperty]
    private bool showFailedUploads;

    [ObservableProperty]
    private string failedUploadsTitle = "";

    [ObservableProperty]
    private string failedUploadsMessage = "";

    private readonly AppLoginService _loginService;
    private readonly AppUpdateService _appUpdateService;

    /// <summary>
    /// Companyportal-Schema der Intune-App. Steht in LSApplicationQueriesSchemes,
    /// sonst darf iOS gar nicht erst nachsehen, ob es installiert ist.
    /// </summary>
    private const string CompanyPortalUri = "companyportal://";

    [ObservableProperty]
    private bool showUpdateBanner;

    /// <summary>Unter dem Mindest-Build: rot statt blau, Uploads ruhen.</summary>
    [ObservableProperty]
    private bool isUpdateRequired;

    [ObservableProperty]
    private string updateBannerTitle = "";

    [ObservableProperty]
    private string updateBannerText = "";

    [ObservableProperty]
    private bool canOpenCompanyPortal;

    public HomeViewModel(
        INavigationService navigationService,
        LocalLeadService localLeadService,
        LeadSyncService leadSyncService,
        AuthSessionService authSessionService,
        TradeFairSelectionService tradeFairSelectionService,
        AppLoginService loginService,
        AppUpdateService appUpdateService)
    {
        _appUpdateService = appUpdateService;
        _loginService = loginService;
        _navigationService = navigationService;
        _localLeadService = localLeadService;
        _leadSyncService = leadSyncService;
        _authSessionService = authSessionService;
        _tradeFairSelectionService = tradeFairSelectionService;

        DisplayName = Texts.Get("Common_User");
        SyncStatusText = Texts.Get("Home_Synced");
        PendingUploadsText = Texts.Get("Home_PendingUploadsZero");
        DraftsText = Texts.Get("Home_NoDrafts");
        SyncButtonText = Texts.Get("Menu_Sync");
        TradeFairHeaderText = Texts.Format("Home_TradeFairHeaderFormat", Texts.Get("TradeFair_Select"));
        Title = Texts.Get("App_Name");
    }

    /// <summary>
    /// Meldet die Startseite fuer Speichermeldungen an, solange sie sichtbar ist.
    /// </summary>
    /// <remarks>
    /// Frueher geschah das im Konstruktor, ohne je wieder abzumelden. Das
    /// statische Ereignis hielt so jedes je erzeugte ViewModel am Leben, und
    /// nach einem erneuten Anmelden luden mehrere davon bei jeder Meldung die
    /// Startseite nach. Was eintrifft, waehrend die Seite nicht sichtbar ist,
    /// holt <see cref="LoadAsync"/> beim naechsten Erscheinen ab.
    /// </remarks>
    public void Attach()
    {
        LeadSaveNotificationState.Published -= OnSaveNotificationPublished;
        LeadSaveNotificationState.Published += OnSaveNotificationPublished;
        _appUpdateService.Changed -= OnAppUpdateChanged;
        _appUpdateService.Changed += OnAppUpdateChanged;
    }

    public void Detach()
    {
        LeadSaveNotificationState.Published -= OnSaveNotificationPublished;
        _appUpdateService.Changed -= OnAppUpdateChanged;
    }

    private void OnAppUpdateChanged(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => _ = ApplyUpdateStateAsync());

    /// <summary>
    /// Hinweis auf eine neuere App-Version. Die App kann sich nicht selbst
    /// aktualisieren; sie sagt nur Bescheid und fuehrt zum Unternehmensportal.
    /// </summary>
    private async Task ApplyUpdateStateAsync()
    {
        var title = _appUpdateService.BannerTitle;

        ShowUpdateBanner = title is not null;
        IsUpdateRequired = _appUpdateService.State == AppUpdateState.Required;
        UpdateBannerTitle = title ?? "";
        UpdateBannerText = _appUpdateService.BannerText ?? "";

        if (ShowUpdateBanner)
        {
            try
            {
                CanOpenCompanyPortal = await Launcher.Default.CanOpenAsync(CompanyPortalUri);
            }
            catch (Exception)
            {
                CanOpenCompanyPortal = false;
            }
        }
    }

    [RelayCommand]
    private async Task OpenCompanyPortalAsync()
    {
        try
        {
            await Launcher.Default.TryOpenAsync(CompanyPortalUri);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Unternehmensportal liess sich nicht oeffnen: " + ex);
        }
    }

    /// <summary>
    /// Die Startseite zeigt den Umschalter. Die Zahlen und Statuszeilen
    /// entstehen hier im ViewModel, deshalb werden sie neu geladen.
    /// </summary>
    public override void ApplyLanguage()
    {
        Title = Texts.Get("App_Name");
        SyncButtonText = Texts.Get("Menu_Sync");

        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        DisplayName = await _authSessionService.GetDisplayNameAsync();
        var tradeFair = await _tradeFairSelectionService.GetSelectedLabelOrFallbackAsync();
        TradeFairHeaderText = Texts.Format("Home_TradeFairHeaderFormat", tradeFair);

        // Der Kalendertag des Geraets, nicht der UTC-Tag: Wer abends um zehn
        // erfasst, erwartet den Lead unter "Heute".
        var selectedTradeFair = await _tradeFairSelectionService.GetSelectedAsync();
        var stats = await _localLeadService.GetHomeStatsAsync(
            DateTime.Today.ToUniversalTime(),
            selectedTradeFair?.Key);

        LeadsToday = stats.Today;
        LeadsAtTradeFair = stats.TradeFair;
        OpenDrafts = stats.Drafts;

        await LoadFailedUploadsAsync();
        await ApplyUpdateStateAsync();

        var drafts = await _localLeadService.CountDraftsAsync();
        var pending = await _localLeadService.CountPendingAsync();

        DraftsText = drafts == 0
            ? Texts.Get("Home_NoLocalLeads")
            : Texts.Format("Home_LocalLeadsFormat", drafts);

        PendingUploadsText = pending.HasAny
            ? Texts.Format("Home_PendingWaitingFormat", pending.Describe(Texts.Language))
            : Texts.Get("Home_NoPendingUploads");

        SyncStatusText = pending.HasAny
            ? Texts.Get("Home_UploadsPending")
            : Texts.Get("Home_Synced");

        // Offene Leads eines Kollegen kann niemand ausser ihm selbst hochladen.
        // Ohne diesen Hinweis laegen sie unsichtbar auf dem Geraet. Auf einem
        // geteilten Geraet gehen sie im Hintergrund in seinem Namen hoch;
        // dann steht hier nur, wie viele noch warten - ohne Namen.
        var foreignPending = await _localLeadService.CountForeignPendingAsync();
        IsSharedDevice = await _authSessionService.IsSharedDeviceAsync();

        ShowForeignPendingWarning = foreignPending > 0;
        ForeignPendingText = IsSharedDevice
            ? Texts.Format("Shared_ColleaguesPendingFormat", foreignPending)
            : foreignPending == 1
                ? Texts.Get("Home_ForeignLeadsOne")
                : Texts.Format("Home_ForeignLeadsManyFormat", foreignPending);
        ShowUnassignedDataWarning = await _localLeadService.HasUnassignedDataAsync();

        var lastSync = await _authSessionService.GetLastSyncUtcAsync();

        LastSyncText = lastSync is null
            ? Texts.Get("Home_NeverSynced")
            : Texts.Format("Home_LastSyncFormat", lastSync.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));

        ApplyPendingSaveNotification();
    }

    /// <summary>
    /// Hinweis auf Uploads, die beim letzten Versuch scheiterten.
    /// </summary>
    /// <remarks>
    /// Bisher stand das nur als graue Zeile auf der Sync-Karte und ging unter.
    /// Ein Lead, der tagelang auf dem Geraet haengt, ist am Messestand aber
    /// genau das, was niemand bemerkt, bis das Geraet verloren geht.
    /// </remarks>
    private async Task LoadFailedUploadsAsync()
    {
        var failed = await _localLeadService.GetFailedUploadsAsync();

        ShowFailedUploads = failed.HasAny;

        if (!failed.HasAny)
        {
            FailedUploadsTitle = "";
            FailedUploadsMessage = "";
            return;
        }

        FailedUploadsTitle = Texts.Format("Home_FailedUploadsTitleFormat", failed.Counts.Describe(Texts.Language));
        FailedUploadsMessage = string.IsNullOrWhiteSpace(failed.LastError)
            ? Texts.Get("Home_FailedUploadsHint")
            : Texts.Format("Home_FailedUploadsReasonFormat", Shorten(failed.LastError.Trim(), 140));
    }

    private static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";

    [RelayCommand]
    private Task CaptureBusinessCardAsync()
    {
        return _navigationService.GoToLeadWizardAsync(startMode: LeadStartMode.Photo);
    }

    [RelayCommand]
    private Task PickBusinessCardPhotoAsync()
    {
        return _navigationService.GoToLeadWizardAsync(startMode: LeadStartMode.Gallery);
    }

    [RelayCommand]
    private Task ScanQrCodeAsync()
    {
        return _navigationService.GoToLeadWizardAsync(startMode: LeadStartMode.Qr);
    }

    [RelayCommand]
    private Task CreateManualLeadAsync()
    {
        return _navigationService.GoToLeadWizardAsync(startMode: LeadStartMode.Manual);
    }

    [RelayCommand]
    private Task NewLeadAsync()
    {
        return _navigationService.GoToNewLeadStartAsync();
    }

    /// <summary>
    /// "Der Naechste bitte": PIN und Leads bleiben, nur die Sitzung endet.
    /// </summary>
    [RelayCommand]
    private async Task SignOutAsync()
    {
        await _loginService.SignOutAsync(keepPasswordlessSignIn: true);
        await _navigationService.GoToLoginAsync();
    }

    [RelayCommand]
    private Task DraftsAsync()
    {
        return _navigationService.GoToDraftsAsync();
    }

    [RelayCommand]
    private Task HistoryAsync()
    {
        return _navigationService.GoToHistoryAsync();
    }

    [RelayCommand]
    private async Task SyncAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            SyncButtonText = Texts.Get("Home_Syncing");

            await _leadSyncService.SyncPendingAsync();
            await LoadAsync();
        }
        finally
        {
            SyncButtonText = Texts.Get("Menu_Sync");
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task SettingsAsync()
    {
        return _navigationService.GoToSettingsAsync();
    }

    [RelayCommand]
    private Task OpenSyncAsync()
    {
        return _navigationService.GoToSyncAsync();
    }

    [RelayCommand]
    private async Task OpenMenuAsync()
    {
        var drafts = Texts.Get("Menu_Drafts");
        var history = Texts.Get("Menu_History");
        var sync = Texts.Get("Menu_Sync");
        var settings = Texts.Get("Menu_Settings");

        var action = await Shell.Current.DisplayActionSheetAsync(
            Texts.Get("App_Name"),
            Texts.Get("Common_Cancel"),
            null,
            drafts,
            history,
            sync,
            settings);

        if (action == drafts)
        {
            await DraftsAsync();
        }
        else if (action == history)
        {
            await HistoryAsync();
        }
        else if (action == sync)
        {
            await SyncAsync();
        }
        else if (action == settings)
        {
            await SettingsAsync();
        }
    }

    private void ApplyPendingSaveNotification()
    {
        var notification = LeadSaveNotificationState.Consume();
        if (notification is null)
        {
            return;
        }

        ShowSaveNotification(notification);
    }

    private void OnSaveNotificationPublished(LeadSaveNotification notification)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            // Angezeigt ist sie jetzt; beim naechsten Laden nicht noch einmal.
            LeadSaveNotificationState.Consume();
            ShowSaveNotification(notification);
            _ = LoadAsync();
        });
    }

    private void ShowSaveNotification(LeadSaveNotification notification)
    {
        ShowSaveBannerSyncing = notification.Kind == LeadSaveNotificationKind.Syncing;
        ShowSaveBannerSynced = notification.Kind == LeadSaveNotificationKind.Synced;
        ShowSaveBannerLocalOnly = notification.Kind is LeadSaveNotificationKind.LocalOnly or LeadSaveNotificationKind.PartiallySynced;
        ShowSaveBanner = true;

        SaveBannerTitle = Texts.Get(notification.Kind switch
        {
            LeadSaveNotificationKind.Synced => "LeadSaved_SyncedTitle",
            LeadSaveNotificationKind.Syncing => "LeadSaved_SyncingTitle",
            LeadSaveNotificationKind.PartiallySynced => "LeadSaved_PartialTitle",
            _ => "LeadSaved_LocalTitle"
        });

        SaveBannerMessage = Texts.Get(notification.Kind switch
        {
            LeadSaveNotificationKind.Synced => "LeadSaved_SyncedText",
            LeadSaveNotificationKind.Syncing => "LeadSaved_SyncingText",
            LeadSaveNotificationKind.PartiallySynced => "LeadSaved_PartialText",
            _ => "LeadSaved_LocalText"
        });

        _saveBannerCts?.Cancel();
        _saveBannerCts = new CancellationTokenSource();
        _ = HideSaveBannerAfterDelayAsync(_saveBannerCts.Token);
    }

    private async Task HideSaveBannerAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(6), cancellationToken);
            ShowSaveBanner = false;
            ShowSaveBannerSyncing = false;
            ShowSaveBannerSynced = false;
            ShowSaveBannerLocalOnly = false;
        }
        catch (TaskCanceledException)
        {
        }
    }
}
