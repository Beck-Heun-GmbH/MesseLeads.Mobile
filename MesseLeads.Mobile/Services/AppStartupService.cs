using System.Diagnostics;

namespace MesseLeads.Mobile.Services;

public sealed class AppStartupService
{
    private static readonly TimeSpan LookupRefreshInterval = TimeSpan.FromMinutes(5);

    private DateTime _lastLookupRefreshUtc = DateTime.MinValue;
    private IDispatcherTimer? _sessionExpiryTimer;

    private readonly AuthSessionService _sessionService;
    private readonly INavigationService _navigationService;
    private readonly LookupSyncService _lookupSyncService;
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly AutoSyncService _autoSyncService;
    private readonly AppLoginService _loginService;
    private readonly OfflineLoginService _offlineLoginService;
    private readonly UserActivityTracker _activityTracker;
    private readonly AppUpdateService _appUpdateService;

    public AppStartupService(
        AuthSessionService sessionService,
        INavigationService navigationService,
        LookupSyncService lookupSyncService,
        TradeFairSelectionService tradeFairSelectionService,
        AutoSyncService autoSyncService,
        AppLoginService loginService,
        OfflineLoginService offlineLoginService,
        UserActivityTracker activityTracker,
        AppUpdateService appUpdateService)
    {
        _appUpdateService = appUpdateService;
        _activityTracker = activityTracker;
        _offlineLoginService = offlineLoginService;
        _sessionService = sessionService;
        _navigationService = navigationService;
        _lookupSyncService = lookupSyncService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _autoSyncService = autoSyncService;
        _loginService = loginService;
    }

    public async Task StartAsync()
    {
        // Vor allem anderen und ohne Anmeldung: Auch wer auf der Loginseite
        // landet, soll beim naechsten Blick auf die Startseite den Hinweis sehen.
        _appUpdateService.CheckInBackground(force: true);

        await ObserveClockSafelyAsync();

        if (!await TrackSessionExpiryAsync())
        {
            _sessionService.EndSession();

            await _navigationService.GoToLoginAsync();
            StartSharedDeviceUploadsSafely();
            return;
        }

        // Eine Offline-Sitzung aus dem letzten Lauf: Wenn inzwischen wieder
        // Netz da ist, holt das hier die richtige Sitzung nach. Ohne erneute
        // Biometrie-Abfrage, denn entsperrt ist die App bereits.
        await TryRestoreServerSessionSafelyAsync();

        var mustChangePassword =
            await _sessionService.MustChangePasswordAsync();

        if (mustChangePassword)
        {
            await _navigationService.GoToChangePasswordAsync();
            return;
        }

        // Geteiltes Geraet: Jeder Benutzer braucht ein eigenes Geraete-Token,
        // damit seine Leads auch nach dem Abmelden hochgehen, und eine PIN.
        await _loginService.EnsureSharedDeviceTokenAsync();

        if (await _loginService.NeedsDevicePinAsync())
        {
            await _navigationService.GoToDevicePinAsync();
            return;
        }

        await ContinueAfterAuthenticationAsync();
    }

    public async Task ContinueAfterAuthenticationAsync()
    {
        if (!await _tradeFairSelectionService.HasSelectionAsync())
        {
            await _navigationService.GoToTradeFairSelectionAsync();
            return;
        }

        // Ab hier steht ein Token bereit, also kann der automatische Abgleich
        // auf eine Verbindung horchen.
        StartAutoSyncSafely();

        RefreshLookupsInBackground(force: true);

        await _navigationService.GoToHomeAsync();
    }

    /// <summary>
    /// Startet die Verbindungsüberwachung, ohne den Start zu gefährden.
    /// </summary>
    /// <remarks>
    /// Eine Ausnahme an dieser Stelle landet im Catch von
    /// <c>App.DispatchStartup</c> - und das beendet die Sitzung und schickt
    /// den Benutzer zum Login. Fuer eine Bequemlichkeit, die im Zweifel auch
    /// ohne Verbindungsüberwachung auskommt, ist das der falsche Preis: Der
    /// Knopf auf der Sync-Seite tut es dann weiterhin.
    /// </remarks>
    private void StartAutoSyncSafely()
    {
        try
        {
            _autoSyncService.Start();
            _autoSyncService.TriggerOnResume();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Automatischer Abgleich konnte nicht gestartet werden: " + ex);
        }
    }

    /// <summary>
    /// Geteiltes Geraet: Auch auf der Loginseite gehen die Leads der Kollegen
    /// hoch, sobald Verbindung da ist. Genau dann liegt das iPad oft herum.
    /// </summary>
    private async void StartSharedDeviceUploadsSafely()
    {
        try
        {
            if (await _sessionService.IsSharedDeviceAsync())
            {
                StartAutoSyncSafely();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Hintergrund-Upload fuer geteiltes Geraet nicht gestartet: " + ex);
        }
    }

    /// <summary>
    /// Die App kommt wieder nach vorne.
    /// </summary>
    /// <remarks>
    /// Guter Zeitpunkt fuer beides: Stammdaten auffrischen und nachsehen, ob
    /// inzwischen offene Leads rausgehen koennen - typischerweise genau dann,
    /// wenn jemand mit dem Geraet die Halle verlassen hat.
    /// </remarks>
    public async Task HandleResumeAsync()
    {
        // Typischer Fall: Intune hat das Update installiert, waehrend die App
        // im Hintergrund lag - oder eine neue Version ist inzwischen freigegeben.
        _appUpdateService.CheckInBackground();

        await ObserveClockSafelyAsync();

        // Nicht hier als Bedienung zaehlen: Wer das iPad nach fuenf Stunden
        // aufweckt, soll sich neu anmelden muessen.

        if (!await TrackSessionExpiryAsync())
        {
            await EndExpiredSessionAsync();
            StartSharedDeviceUploadsSafely();
            return;
        }

        await TryRestoreServerSessionSafelyAsync();
        await RefreshLookupsOnResumeAsync();
        StartAutoSyncSafely();
    }

    /// <summary>
    /// Haelt fest, wie spaet es schon einmal war.
    /// </summary>
    /// <remarks>
    /// Damit verlaengert eine zurueckgestellte Geraeteuhr die Offline-Frist
    /// nicht (siehe <see cref="Models.OfflineLoginGuard"/>).
    /// </remarks>
    private async Task ObserveClockSafelyAsync()
    {
        try
        {
            await _offlineLoginService.ObserveClockAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Uhrzeit konnte nicht vermerkt werden: " + ex);
        }
    }

    /// <summary>
    /// Macht aus einer Offline-Sitzung wieder eine echte, sobald es geht.
    /// </summary>
    /// <remarks>
    /// Scheitern ist der Normalfall - meistens, weil immer noch kein Netz da
    /// ist. Das darf den Start so wenig kippen wie den Wechsel nach vorne.
    /// </remarks>
    private async Task TryRestoreServerSessionSafelyAsync()
    {
        try
        {
            await _loginService.TryRestoreServerSessionAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Sitzung konnte nicht erneuert werden: " + ex);
        }
    }

    private async Task<bool> TrackSessionExpiryAsync()
    {
        _sessionExpiryTimer?.Stop();

        if (!await _sessionService.IsUnlockedAsync() ||
            await _sessionService.GetExpirationUtcAsync() is not { } expiration)
        {
            return false;
        }

        var remaining = expiration - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            return false;
        }

        if (_sessionExpiryTimer is null && Application.Current?.Dispatcher is { } dispatcher)
        {
            _sessionExpiryTimer = dispatcher.CreateTimer();
            _sessionExpiryTimer.IsRepeating = false;
            _sessionExpiryTimer.Tick += OnSessionExpiry;
        }

        if (_sessionExpiryTimer is not null)
        {
            _sessionExpiryTimer.Interval = remaining;
            _sessionExpiryTimer.Start();
        }

        return true;
    }

    private async void OnSessionExpiry(object? sender, EventArgs e)
    {
        try
        {
            // Wer zwischendurch getippt hat, bekommt die Zeit gutgeschrieben.
            await _activityTracker.FlushAsync();

            if (!await TrackSessionExpiryAsync())
            {
                await EndExpiredSessionAsync();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Sitzungsablauf konnte nicht verarbeitet werden: " + ex);
        }
    }

    private async Task EndExpiredSessionAsync()
    {
        // Steht schon nichts mehr in der Ablage, hat ein anderer Weg - etwa
        // der 401-Handler - bereits abgemeldet. Dann hier nicht noch einmal.
        if (await _sessionService.GetUserIdAsync() is null)
        {
            return;
        }

        _sessionService.EndSession();
        SessionExpiredNotice.Raise();
        await _navigationService.GoToLoginAsync();
    }

    /// <summary>
    /// Holt die Stammdaten neu vom Server. Beim App-Start erzwungen, bei jedem
    /// Zurückkehren in die App nur, wenn der letzte Abgleich länger her ist.
    /// </summary>
    public void RefreshLookupsInBackground(bool force = false)
    {
        _ = RefreshLookupsAsync(force);
    }

    public async Task RefreshLookupsOnResumeAsync()
    {
        if (!await _sessionService.HasValidSessionAsync() ||
            !await _tradeFairSelectionService.HasSelectionAsync())
        {
            return;
        }

        await RefreshLookupsAsync(force: false);
    }

    private async Task RefreshLookupsAsync(bool force)
    {
        if (!force && DateTime.UtcNow - _lastLookupRefreshUtc < LookupRefreshInterval)
        {
            return;
        }

        try
        {
            // Der Download ersetzt den lokalen Bestand vollständig, damit auf dem Server
            // gelöschte oder deaktivierte Stammdaten auch in der App verschwinden.
            var count = await _lookupSyncService.DownloadAsync();
            _lastLookupRefreshUtc = DateTime.UtcNow;
            Debug.WriteLine($"Stammdaten aktualisiert: {count}");
        }
        catch (Exception ex)
        {
            // Ohne Verbindung bleibt der zuletzt geladene Bestand erhalten.
            Debug.WriteLine("Automatischer Stammdaten-Download fehlgeschlagen: " + ex);
        }
    }
}
