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
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly LocalLeadService _localLeadService;
    private readonly AppLoginService _loginService;
    private readonly SharedDeviceService _sharedDevice;

    /// <summary>
    /// Verhindert, dass das Zuruecksetzen des Schalters nach einem Fehlschlag
    /// gleich den naechsten Versuch ausloest.
    /// </summary>
    private bool _isApplyingBiometricSetting;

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
    [NotifyPropertyChangedFor(nameof(HasDeleteOwnDataStatus))]
    private string deleteOwnDataStatusText = "";

    public bool HasDeleteOwnDataStatus => !string.IsNullOrEmpty(DeleteOwnDataStatusText);

    /// <summary>Das Geraet kann Biometrie - sonst bleibt der Abschnitt verborgen.</summary>
    [ObservableProperty]
    private bool isBiometricSupported;

    [ObservableProperty]
    private bool isBiometricLoginEnabled;

    [ObservableProperty]
    private string biometricTitle = "";

    [ObservableProperty]
    private string biometricStatusText = "";

    [ObservableProperty]
    private string offlineLoginText = "";

    // ---- Geteiltes Geraet ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeTradeFair))]
    [NotifyPropertyChangedFor(nameof(SharedDeviceButtonText))]
    private bool isSharedDevice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeTradeFair))]
    private bool isAdmin;

    [ObservableProperty]
    private string sharedDeviceStatusText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSharedDeviceUsers))]
    private bool hasSharedDeviceUsers;

    public bool HasNoSharedDeviceUsers => !HasSharedDeviceUsers;

    /// <summary>Initialen fuer den Kreis im Kopf der Seite.</summary>
    public string Initials => BuildInitials(DisplayName);

    /// <summary>Rolle und Modus als kurze Zeile unter dem Namen.</summary>
    public string AccountDetailText => string.Join(" · ", new[]
    {
        IsAdmin ? Texts.Get("Settings_RoleAdmin") : Texts.Get("Settings_RoleUser"),
        IsSharedDevice ? Texts.Get("Shared_Title") : null
    }.Where(x => !string.IsNullOrEmpty(x)));

    /// <summary>Nur Admins koennen umschalten; alle anderen sehen den Abschnitt nur, wenn er an ist.</summary>
    public bool ShowSharedDeviceSection => IsAdmin || IsSharedDevice;

    public string SharedDeviceStateText => Texts.Get(IsSharedDevice ? "Settings_On" : "Settings_Off");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LookupGroupsToggleText))]
    private bool showLookupGroupDetails;

    public string LookupGroupsToggleText =>
        Texts.Get(ShowLookupGroupDetails ? "Settings_MasterDataHideGroups" : "Settings_MasterDataShowGroups");

    private readonly AppUpdateService _appUpdateService;

    /// <summary>Stand der Updatepruefung unter der Versionszeile; leer, solange nichts bekannt ist.</summary>
    public string UpdateStatusText => _appUpdateService.StatusText ?? "";

    public bool HasUpdateStatus => _appUpdateService.StatusText is not null;

    public string FooterText => Texts.Format(
        "Settings_FooterFormat",
        AppInfo.VersionString,
        AppInfo.BuildString,
        ServerUrl.Replace("https://", "", StringComparison.OrdinalIgnoreCase).TrimEnd('/'));

    [RelayCommand]
    private void ToggleLookupGroups() => ShowLookupGroupDetails = !ShowLookupGroupDetails;

    partial void OnDisplayNameChanged(string value) => OnPropertyChanged(nameof(Initials));

    partial void OnIsAdminChanged(bool value) => RaiseAccountState();

    partial void OnIsSharedDeviceChanged(bool value) => RaiseAccountState();

    private void RaiseAccountState()
    {
        OnPropertyChanged(nameof(AccountDetailText));
        OnPropertyChanged(nameof(ShowSharedDeviceSection));
        OnPropertyChanged(nameof(SharedDeviceStateText));
    }

    private static string BuildInitials(string? name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant()
        };
    }

    /// <summary>Auf einem geteilten Geraet gilt die Messe fuer alle - aendern darf sie nur ein Admin.</summary>
    public bool CanChangeTradeFair => !IsSharedDevice || IsAdmin;

    public string SharedDeviceButtonText =>
        Texts.Get(IsSharedDevice ? "Shared_Disable" : "Shared_Enable");

    public ObservableCollection<SharedDeviceUserItem> SharedDeviceUsers { get; } = [];

    public ObservableCollection<LookupGroupSummary> LookupGroups { get; } = [];
    public ObservableCollection<TradeFairSelection> TradeFairs { get; } = [];

    public SettingsViewModel(
        INavigationService navigationService,
        LookupSyncService lookupSyncService,
        AuthSessionService authSessionService,
        TradeFairSelectionService tradeFairSelectionService,
        LocalLeadService localLeadService,
        AppLoginService loginService,
        SharedDeviceService sharedDevice,
        AppUpdateService appUpdateService)
    {
        _appUpdateService = appUpdateService;
        _sharedDevice = sharedDevice;
        _navigationService = navigationService;
        _lookupSyncService = lookupSyncService;
        _authSessionService = authSessionService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _localLeadService = localLeadService;
        _loginService = loginService;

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
        OnPropertyChanged(nameof(UpdateStatusText));

        LookupStatusText = _lookupCount is null
            ? Texts.Get("Settings_MasterDataNotLoaded")
            : _lookupCount == 0
                ? Texts.Get("Settings_MasterDataNotLoaded")
                : Texts.Format("Settings_MasterDataStoredFormat", _lookupCount);

        TradeFairStatusText = TradeFairs.Count == 0
            ? Texts.Get("TradeFair_NoneActive")
            : Texts.Get(CanChangeTradeFair ? "Settings_TradeFairHint" : "Shared_TradeFairAdminOnly");

        OnPropertyChanged(nameof(LookupGroupsToggleText));
        OnPropertyChanged(nameof(FooterText));
        RaiseAccountState();

        OnPropertyChanged(nameof(IsGerman));
        OnPropertyChanged(nameof(IsEnglish));

        // Die Messenamen kommen aus den Stammdaten und haengen an berechneten
        // Eigenschaften ohne eigene Benachrichtigung. Neu laden ist der
        // kuerzeste Weg, damit Auswahl und Kopfzeile die Sprache mitmachen.
        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        OnPropertyChanged(nameof(UpdateStatusText));
        OnPropertyChanged(nameof(HasUpdateStatus));
        DisplayName = await _authSessionService.GetDisplayNameAsync();
        await LoadSharedDeviceStateAsync();

        var count = await _lookupSyncService.CountAsync();
        _lookupCount = count;
        LookupStatusText = count == 0
            ? Texts.Get("Settings_MasterDataNotLoaded")
            : Texts.Format("Settings_MasterDataStoredFormat", count);

        await LoadLookupGroupsAsync();
        await LoadBiometricStateAsync();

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

    /// <summary>
    /// Meldet ab und fragt vorher, was mit der Anmeldung ohne Passwort
    /// geschehen soll.
    /// </summary>
    /// <remarks>
    /// Frueher raeumte das Abmelden Geraete-Token und Offline-Nachweis
    /// wortlos mit weg. Gedacht war das fuer Standgeraete, die reihum gehen -
    /// in der Praxis ist das Abmelden aber der uebliche Weg zur Loginseite,
    /// und so verschwand die eben eingeschaltete Biometrie genau auf dem Weg
    /// dorthin, wo sie haette auftauchen sollen.
    /// </remarks>
    [RelayCommand]
    private async Task LogoutAsync()
    {
        // Geteiltes Geraet: Abmelden heisst nur "der Naechste bitte". PIN und
        // Geraete-Token bleiben, die Leads gehen weiter im Hintergrund hoch.
        if (IsSharedDevice)
        {
            await _loginService.SignOutAsync(keepPasswordlessSignIn: true);
            await _navigationService.GoToLoginAsync();
            return;
        }

        var keepPasswordlessSignIn = false;

        if (await _loginService.IsBiometricLoginEnabledAsync())
        {
            keepPasswordlessSignIn = await Shell.Current.DisplayAlertAsync(
                Texts.Get("Settings_Logout"),
                Texts.Get("Settings_LogoutKeepQuestion"),
                Texts.Get("Settings_LogoutKeep"),
                Texts.Get("Settings_LogoutRemove"));
        }

        if (!keepPasswordlessSignIn && !await ConfirmSignOutWithoutConnectionAsync())
        {
            return;
        }

        if (!await _loginService.SignOutAsync(keepPasswordlessSignIn))
        {
            await Shell.Current.DisplayAlertAsync(
                Texts.Get("Settings_Logout"),
                Texts.Get("Settings_LogoutServerUnavailable"),
                "OK");
        }

        await _navigationService.GoToLoginAsync();
    }

    /// <summary>
    /// Warnt, wenn das Abmelden ohne Verbindung in eine Sackgasse fuehrt.
    /// </summary>
    /// <remarks>
    /// Die Anmeldung mit Passwort braucht den Server. Wer sich in einer Halle
    /// ohne Netz abmeldet und dabei auch den Offline-Nachweis wegwirft, kommt
    /// bis zur naechsten Verbindung in die App nicht mehr herein - mitten auf
    /// der Messe der denkbar schlechteste Moment dafuer.
    /// </remarks>
    private static async Task<bool> ConfirmSignOutWithoutConnectionAsync()
    {
        if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
        {
            return true;
        }

        return await Shell.Current.DisplayAlertAsync(
            Texts.Get("Settings_Logout"),
            Texts.Get("Settings_LogoutOfflineWarning"),
            Texts.Get("Settings_Logout"),
            Texts.Get("Common_Cancel"));
    }

    /// <summary>
    /// Liest, was das Geraet kann und was bereits eingerichtet ist.
    /// </summary>
    private async Task LoadBiometricStateAsync()
    {
        var availability = await _loginService.GetBiometricAvailabilityAsync();
        var method = await _loginService.GetBiometricMethodAsync();

        BiometricTitle = Texts.Format(
            "Biometric_TitleFormat",
            Texts.Get(method switch
            {
                BiometricMethod.Face => "Biometric_MethodFace",
                BiometricMethod.Fingerprint => "Biometric_MethodFingerprint",
                _ => "Biometric_MethodGeneric"
            }));

        // Auf einem geteilten Geraet gibt es die Anmeldung per Biometrie nicht.
        IsBiometricSupported = availability != BiometricAvailability.NoHardware && !IsSharedDevice;

        _isApplyingBiometricSetting = true;
        IsBiometricLoginEnabled = await _loginService.IsBiometricLoginEnabledAsync();
        _isApplyingBiometricSetting = false;

        BiometricStatusText = availability switch
        {
            BiometricAvailability.NotEnrolled => Texts.Get("Biometric_NotEnrolled"),
            BiometricAvailability.Unavailable => Texts.Get("Biometric_Unavailable"),
            _ when !IsBiometricLoginEnabled => Texts.Get("Biometric_Hint"),
            _ => await _loginService.GetDeviceTokenExpiryAsync() is { } expiry
                ? Texts.Format("Biometric_EnabledUntilFormat", expiry.ToLocalTime().ToString("dd.MM.yyyy"))
                : Texts.Get("Biometric_Enabled")
        };

        OfflineLoginText = await _loginService.GetOfflineValidUntilAsync() is { } validUntil
            ? Texts.Format("Settings_OfflineLoginUntilFormat", validUntil.ToLocalTime().ToString("dd.MM.yyyy"))
            : Texts.Get("Settings_OfflineLoginNone");
    }

    /// <summary>
    /// Schaltet die Anmeldung ohne Passwort ein oder aus.
    /// </summary>
    /// <remarks>
    /// Haengt bewusst am Schalter und nicht an einem Knopf, weil beide
    /// Richtungen Serverkontakt brauchen: Einschalten holt ein Geraete-Token,
    /// Ausschalten zieht es zurueck. Scheitert das Einschalten, springt der
    /// Schalter zurueck - sonst stuende dort eine Zusage, die nicht gilt.
    /// </remarks>
    partial void OnIsBiometricLoginEnabledChanged(bool value)
    {
        if (_isApplyingBiometricSetting)
        {
            return;
        }

        _ = ApplyBiometricLoginAsync(value);
    }

    private async Task ApplyBiometricLoginAsync(bool shouldEnable)
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;

            if (!shouldEnable)
            {
                await _loginService.DisableBiometricLoginAsync();
                BiometricStatusText = Texts.Get("Biometric_Disabled");
                return;
            }

            var attempt = await _loginService.EnableBiometricLoginAsync();

            if (attempt.Outcome == LoginOutcome.Success)
            {
                BiometricStatusText = await _loginService.GetDeviceTokenExpiryAsync() is { } expiry
                    ? Texts.Format("Biometric_EnabledUntilFormat", expiry.ToLocalTime().ToString("dd.MM.yyyy"))
                    : Texts.Get("Biometric_Enabled");

                return;
            }

            // Ein abgebrochener Fingerabdruck braucht keinen Dialog: Den hat
            // der Benutzer gerade selbst weggedrueckt.
            await FailBiometricLoginAsync(
                attempt.Message ?? Texts.Get("Biometric_EnableFailed"),
                withDialog: attempt.Outcome != LoginOutcome.BiometricFailed);
        }
        catch (Exception ex)
        {
            await FailBiometricLoginAsync(
                Texts.Format("Common_ErrorFormat", ex.Message),
                withDialog: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Stellt den Schalter zurueck und sagt, warum.
    /// </summary>
    /// <remarks>
    /// Der Dialog ist wichtiger, als er aussieht: Ohne ihn springt der
    /// Schalter nach der bestandenen Fingerabdruckpruefung wortlos zurueck,
    /// und das liest sich wie ein Fehler der App. Der Grund stand bisher nur
    /// klein darunter - gerade dort, wo niemand hinsieht, der eben noch auf
    /// den Schalter geschaut hat.
    /// </remarks>
    private async Task FailBiometricLoginAsync(string message, bool withDialog)
    {
        BiometricStatusText = message;

        _isApplyingBiometricSetting = true;
        IsBiometricLoginEnabled = false;
        _isApplyingBiometricSetting = false;

        if (withDialog)
        {
            await Shell.Current.DisplayAlertAsync(BiometricTitle, message, "OK");
        }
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

    /// <summary>Waehrend die Liste neu geladen wird, ist eine Auswahl kein Wunsch des Benutzers.</summary>
    private bool _loadingTradeFairs;

    /// <summary>
    /// Die Messe gilt, sobald sie gewaehlt ist - ein eigener Speichern-Knopf
    /// brachte nur einen Schritt mehr, den man vergessen konnte.
    /// </summary>
    partial void OnSelectedTradeFairChanged(TradeFairSelection? value)
    {
        if (_loadingTradeFairs || value is null)
        {
            return;
        }

        _ = SaveTradeFairAsync();
    }

    [RelayCommand]
    private async Task SaveTradeFairAsync()
    {
        if (!CanChangeTradeFair)
        {
            TradeFairStatusText = Texts.Get("Shared_TradeFairAdminOnly");
            return;
        }

        if (SelectedTradeFair is null)
        {
            TradeFairStatusText = Texts.Get("TradeFair_PleaseSelect");
            return;
        }

        var current = await _tradeFairSelectionService.GetSelectedAsync();
        if (current?.Key == SelectedTradeFair.Key)
        {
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

        _loadingTradeFairs = true;
        try
        {
            TradeFairs.Clear();

            foreach (var tradeFair in tradeFairs)
            {
                TradeFairs.Add(tradeFair);
            }

            HasTradeFairs = TradeFairs.Count > 0;
            SelectedTradeFair = TradeFairs.FirstOrDefault(x => x.Key == currentSelection?.Key);
        }
        finally
        {
            _loadingTradeFairs = false;
        }

        TradeFairStatusText = TradeFairs.Count == 0
            ? Texts.Get("TradeFair_NoneActive")
            : CanChangeTradeFair
                ? Texts.Get("Settings_TradeFairHint")
                : Texts.Get("Shared_TradeFairAdminOnly");
    }

    private async Task LoadSharedDeviceStateAsync()
    {
        IsSharedDevice = await _sharedDevice.IsEnabledAsync();
        IsAdmin = await _authSessionService.IsAdminAsync();
        SharedDeviceStatusText = Texts.Get(IsAdmin ? "Shared_Hint" : "Shared_AdminOnlyHint");

        SharedDeviceUsers.Clear();

        if (IsSharedDevice)
        {
            var now = DateTime.UtcNow;
            foreach (var account in (await _sharedDevice.GetAccountsAsync())
                         .Where(x => !x.IsRemoved)
                         .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                SharedDeviceUsers.Add(new SharedDeviceUserItem(
                    account.UserId,
                    account.DisplayName,
                    account switch
                    {
                        { IsPinLocked: true } => Texts.Get("Shared_UserLocked"),
                        { HasPin: false } => Texts.Get("Shared_UserNoPin"),
                        _ when account.PinValidUntilUtc <= now => Texts.Get("Shared_UserPinExpired"),
                        _ => Texts.Format(
                            "Shared_UserPinUntilFormat",
                            account.PinValidUntilUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"))
                    },
                    Texts.Format("Shared_RemoveA11yFormat", account.DisplayName)));
            }
        }

        HasSharedDeviceUsers = SharedDeviceUsers.Count > 0;
    }

    /// <summary>
    /// Schaltet den Modus "Geteiltes Geraet" um - nur fuer Admins.
    /// </summary>
    [RelayCommand]
    private async Task ToggleSharedDeviceAsync()
    {
        if (!IsAdmin)
        {
            SharedDeviceStatusText = Texts.Get("Shared_AdminOnly");
            return;
        }

        var enable = !IsSharedDevice;

        if (!await Shell.Current.DisplayAlertAsync(
                Texts.Get("Shared_Title"),
                Texts.Get(enable ? "Shared_EnableQuestion" : "Shared_DisableQuestion"),
                Texts.Get(enable ? "Shared_Enable" : "Shared_Disable"),
                Texts.Get("Common_Cancel")))
        {
            return;
        }

        var attempt = await _loginService.SetSharedDeviceModeAsync(enable);

        if (attempt.Outcome != LoginOutcome.Success)
        {
            await Shell.Current.DisplayAlertAsync(
                Texts.Get("Shared_Title"),
                attempt.Message ?? Texts.Get("Shared_AdminOnly"),
                "OK");
            return;
        }

        await LoadSharedDeviceStateAsync();
        await LoadBiometricStateAsync();
        await LoadTradeFairsAsync();

        // Der Admin ist der erste Benutzer des Geraets und vergibt gleich seine PIN.
        if (enable && await _loginService.NeedsDevicePinAsync())
        {
            await _navigationService.GoToDevicePinAsync();
        }
    }

    /// <summary>
    /// Nimmt einen Benutzer aus der Auswahl auf der Loginseite - nur fuer Admins.
    /// </summary>
    [RelayCommand]
    private async Task RemoveSharedDeviceUserAsync(SharedDeviceUserItem? item)
    {
        if (item is null || !IsAdmin)
        {
            return;
        }

        var pending = await _localLeadService.CountPendingForOwnerAsync(DeviceAccount.OwnerKeyFor(item.UserId));
        var question = Texts.Format("Shared_RemoveQuestionFormat", item.DisplayName);
        if (pending > 0)
        {
            question += "\n\n" + Texts.Format("Shared_RemovePendingFormat", pending);
        }

        if (!await Shell.Current.DisplayAlertAsync(
                Texts.Get("Shared_UsersTitle"),
                question,
                Texts.Get("Shared_Remove"),
                Texts.Get("Common_Cancel")))
        {
            return;
        }

        await _sharedDevice.RemoveUserAsync(item.UserId, pending > 0);
        await LoadSharedDeviceStateAsync();
    }
}

/// <summary>Eine Zeile der Benutzerliste eines geteilten Geraets.</summary>
public sealed record SharedDeviceUserItem(int UserId, string DisplayName, string StatusText, string RemoveDescription);
