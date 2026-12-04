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

    public AppStartupService(
        AuthSessionService sessionService,
        INavigationService navigationService,
        LookupSyncService lookupSyncService,
        TradeFairSelectionService tradeFairSelectionService,
        AutoSyncService autoSyncService)
    {
        _sessionService = sessionService;
        _navigationService = navigationService;
        _lookupSyncService = lookupSyncService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _autoSyncService = autoSyncService;
    }

    public async Task StartAsync()
    {
        if (!await TrackSessionExpiryAsync())
        {
            _sessionService.Logout();

            await _navigationService.GoToLoginAsync();
            return;
        }

        var mustChangePassword =
            await _sessionService.MustChangePasswordAsync();

        if (mustChangePassword)
        {
            await _navigationService.GoToChangePasswordAsync();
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
    /// Die App kommt wieder nach vorne.
    /// </summary>
    /// <remarks>
    /// Guter Zeitpunkt fuer beides: Stammdaten auffrischen und nachsehen, ob
    /// inzwischen offene Leads rausgehen koennen - typischerweise genau dann,
    /// wenn jemand mit dem Geraet die Halle verlassen hat.
    /// </remarks>
    public async Task HandleResumeAsync()
    {
        if (!await TrackSessionExpiryAsync())
        {
            await EndExpiredSessionAsync();
            return;
        }

        await RefreshLookupsOnResumeAsync();
        StartAutoSyncSafely();
    }

    private async Task<bool> TrackSessionExpiryAsync()
    {
        _sessionExpiryTimer?.Stop();

        if (string.IsNullOrWhiteSpace(await _sessionService.GetTokenAsync()) ||
            await _sessionService.GetUserIdAsync() is null ||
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
        if (string.IsNullOrWhiteSpace(await _sessionService.GetTokenAsync()))
        {
            return;
        }

        _sessionService.Logout();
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
