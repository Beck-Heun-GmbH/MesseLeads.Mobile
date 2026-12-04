using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly LookupSyncService _lookupSyncService;
    private readonly AuthSessionService _authSessionService;
    private readonly MobileAuthClient _authClient;
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly LocalLeadService _localLeadService;

    /// <summary>Zuletzt gezaehlte Stammdaten, um den Text nach einem
    /// Sprachwechsel ohne erneutes Laden neu zu bilden.</summary>
    private int? _lookupCount;

    [ObservableProperty]
    private string displayName = "";

    [ObservableProperty]
    private string serverUrl = "https://ml.beck-heun.de:8888/";

    [ObservableProperty]
    private string appVersion = AppInfo.VersionString;

    [ObservableProperty]
    private string lookupStatusText = "";

    [ObservableProperty]
    private bool hasLookupGroups;

    [ObservableProperty]
    private bool hasNoLookupGroups = true;

    [ObservableProperty]
    private string currentTradeFairText = "";

    [ObservableProperty]
    private string tradeFairStatusText = "";

    [ObservableProperty]
    private TradeFairSelection? selectedTradeFair;

    [ObservableProperty]
    private bool hasTradeFairs;

    [ObservableProperty]
    private string deleteOwnDataStatusText = "";

    public ObservableCollection<LookupGroupSummary> LookupGroups { get; } = [];
    public ObservableCollection<TradeFairSelection> TradeFairs { get; } = [];

    public SettingsViewModel(
        INavigationService navigationService,
        LookupSyncService lookupSyncService,
        AuthSessionService authSessionService,
        MobileAuthClient authClient,
        TradeFairSelectionService tradeFairSelectionService,
        LocalLeadService localLeadService)
    {
        _navigationService = navigationService;
        _lookupSyncService = lookupSyncService;
        _authSessionService = authSessionService;
        _authClient = authClient;
        _tradeFairSelectionService = tradeFairSelectionService;
        _localLeadService = localLeadService;

        DisplayName = Texts.Get("Common_User");
        LookupStatusText = Texts.Get("Settings_MasterDataNotLoaded");
        CurrentTradeFairText = Texts.Get("TradeFair_None");
        Title = Texts.Get("Settings_Title");
    }

    public bool IsGerman => Texts.Language.Code == "de";

    public bool IsEnglish => Texts.Language.Code == "en";

    [RelayCommand]
    private void SelectGerman() => Texts.Set(AppLanguage.German);

    [RelayCommand]
    private void SelectEnglish() => Texts.Set(AppLanguage.English);

    /// <summary>
    /// Die Seite zeigt den Umschalter, also werden hier auch die Texte neu
    /// gebildet, die dieses ViewModel selbst zusammensetzt.
    /// </summary>
    public override void ApplyLanguage()
    {
        Title = Texts.Get("Settings_Title");

        LookupStatusText = _lookupCount is null
            ? Texts.Get("Settings_MasterDataNotLoaded")
            : _lookupCount == 0
                ? Texts.Get("Settings_MasterDataNotLoaded")
                : Texts.Format("Settings_MasterDataStoredFormat", _lookupCount);

        TradeFairStatusText = TradeFairs.Count == 0
            ? Texts.Get("TradeFair_NoneActive")
            : Texts.Get("TradeFair_SaveHint");

        OnPropertyChanged(nameof(IsGerman));
        OnPropertyChanged(nameof(IsEnglish));

        // Die Messenamen kommen aus den Stammdaten und haengen an berechneten
        // Eigenschaften ohne eigene Benachrichtigung. Neu laden ist der
        // kuerzeste Weg, damit Auswahl und Kopfzeile die Sprache mitmachen.
        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        DisplayName = await _authSessionService.GetDisplayNameAsync();

        var count = await _lookupSyncService.CountAsync();
        _lookupCount = count;
        LookupStatusText = count == 0
            ? Texts.Get("Settings_MasterDataNotLoaded")
            : Texts.Format("Settings_MasterDataStoredFormat", count);

        await LoadLookupGroupsAsync();

        try
        {
            await LoadTradeFairsAsync();
        }
        catch (Exception ex)
        {
            TradeFairStatusText = Texts.Format("TradeFair_LoadFailedFormat", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DownloadLookupsAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            LookupStatusText = Texts.Get("Settings_MasterDataLoading");

            var count = await _lookupSyncService.DownloadAsync();

            _lookupCount = count;
            LookupStatusText = Texts.Format("Settings_MasterDataDownloadedFormat", count);
            await LoadLookupGroupsAsync();
            await LoadTradeFairsAsync(useServerRefresh: false);
        }
        catch (Exception ex)
        {
            LookupStatusText = Texts.Format("Settings_MasterDataFailedFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        var token = await _authSessionService.GetTokenAsync();
        _authSessionService.Logout();

        if (!string.IsNullOrWhiteSpace(token) && !await _authClient.RevokeSessionAsync(token))
        {
            await Shell.Current.DisplayAlertAsync(
                Texts.Get("Settings_Logout"),
                Texts.Get("Settings_LogoutServerUnavailable"),
                "OK");
        }

        await _navigationService.GoToLoginAsync();
    }

    /// <summary>
    /// Loescht die eigenen Leads, Fotos und Verlaufseintraege vom Geraet.
    /// </summary>
    /// <remarks>
    /// Bewusst getrennt vom Abmelden: Wer das Geraet nur kurz an einen
    /// Kollegen weitergibt, soll seine Daten nach dem Zurueckwechseln wieder
    /// vorfinden. Geloescht wird deshalb nur auf ausdruecklichen Wunsch - und
    /// nur das, was dem angemeldeten Benutzer gehoert.
    ///
    /// Noch nicht hochgeladene Leads gehen dabei verloren. Darauf weist der
    /// Bestaetigungsdialog mit der konkreten Anzahl hin, statt das Loeschen zu
    /// verweigern - die Entscheidung bleibt beim Benutzer.
    /// </remarks>
    [RelayCommand]
    private async Task DeleteOwnDataAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var pending = await _localLeadService.CountPendingAsync();

        var message = pending.HasAny
            ? Texts.Format("Settings_OwnDataDeleteQuestionPendingFormat", pending.Describe(Texts.Language))
            : Texts.Get("Settings_OwnDataDeleteQuestion");

        var confirmed = await Shell.Current.DisplayAlertAsync(
            Texts.Get("Settings_OwnDataDelete"),
            message,
            Texts.Get("Common_Delete"),
            Texts.Get("Common_Cancel"));

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;

            var deleted = await _localLeadService.DeleteOwnDataAsync();

            DeleteOwnDataStatusText = deleted switch
            {
                0 => Texts.Get("Settings_OwnDataDeletedNone"),
                1 => Texts.Get("Settings_OwnDataDeletedOne"),
                _ => Texts.Format("Settings_OwnDataDeletedFormat", deleted)
            };
        }
        catch (Exception ex)
        {
            DeleteOwnDataStatusText = Texts.Format("Settings_OwnDataDeleteFailedFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadLookupGroupsAsync()
    {
        LookupGroups.Clear();

        var items = await _lookupSyncService.GetAllAsync();

        foreach (var group in items
                     .GroupBy(x => x.Group)
                     .OrderBy(x => x.Key))
        {
            LookupGroups.Add(new LookupGroupSummary
            {
                Group = group.Key,
                Count = group.Count()
            });
        }

        HasLookupGroups = LookupGroups.Count > 0;
        HasNoLookupGroups = !HasLookupGroups;
    }

    [RelayCommand]
    private async Task RefreshTradeFairsAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            TradeFairStatusText = Texts.Get("TradeFair_Loading");
            await LoadTradeFairsAsync(useServerRefresh: true);
        }
        catch (Exception ex)
        {
            TradeFairStatusText = Texts.Format("TradeFair_LoadFailedFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveTradeFairAsync()
    {
        if (SelectedTradeFair is null)
        {
            TradeFairStatusText = Texts.Get("TradeFair_PleaseSelect");
            return;
        }

        await _tradeFairSelectionService.SaveSelectionAsync(SelectedTradeFair);
        CurrentTradeFairText = SelectedTradeFair.DisplayLabel;
        TradeFairStatusText = Texts.Get("TradeFair_Saved");
    }

    private async Task LoadTradeFairsAsync(bool useServerRefresh = false)
    {
        var currentSelection = await _tradeFairSelectionService.GetSelectedAsync();
        CurrentTradeFairText = currentSelection?.DisplayLabel ?? Texts.Get("TradeFair_None");

        List<TradeFairSelection> tradeFairs;

        if (useServerRefresh)
        {
            tradeFairs = await _tradeFairSelectionService.DownloadTradeFairsAsync();
        }
        else
        {
            tradeFairs = await _tradeFairSelectionService.GetLocalTradeFairsAsync();
            if (tradeFairs.Count == 0)
            {
                tradeFairs = await _tradeFairSelectionService.EnsureTradeFairsAvailableAsync();
            }
        }

        TradeFairs.Clear();

        foreach (var tradeFair in tradeFairs)
        {
            TradeFairs.Add(tradeFair);
        }

        HasTradeFairs = TradeFairs.Count > 0;
        SelectedTradeFair =
            TradeFairs.FirstOrDefault(x => x.Key == currentSelection?.Key) ??
            TradeFairs.FirstOrDefault();

        TradeFairStatusText = TradeFairs.Count == 0
            ? Texts.Get("TradeFair_NoneActive")
            : Texts.Get("TradeFair_SaveHint");
    }
}
