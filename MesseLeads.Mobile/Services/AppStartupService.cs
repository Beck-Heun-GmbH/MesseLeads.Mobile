using System.Diagnostics;

namespace MesseLeads.Mobile.Services;

public sealed class AppStartupService
{
    private static readonly TimeSpan LookupRefreshInterval = TimeSpan.FromMinutes(5);

    private DateTime _lastLookupRefreshUtc = DateTime.MinValue;

    private readonly AuthSessionService _sessionService;
    private readonly INavigationService _navigationService;
    private readonly LookupSyncService _lookupSyncService;
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly LocalLeadService _localLeadService;
    private readonly SyncHistoryService _syncHistoryService;
    private readonly AutoSyncService _autoSyncService;

    public AppStartupService(
        AuthSessionService sessionService,
        INavigationService navigationService,
        LookupSyncService lookupSyncService,
        TradeFairSelectionService tradeFairSelectionService,
        LocalLeadService localLeadService,
        SyncHistoryService syncHistoryService,
        AutoSyncService autoSyncService)
    {
        _sessionService = sessionService;
        _navigationService = navigationService;
        _lookupSyncService = lookupSyncService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _localLeadService = localLeadService;
        _syncHistoryService = syncHistoryService;
        _autoSyncService = autoSyncService;
    }

    public async Task StartAsync()
    {
        var hasValidSession =
            await _sessionService.HasValidSessionAsync();

        if (!hasValidSession)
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
        // Leads aus der Zeit vor der Besitzer-Zuordnung einsammeln. Laeuft nach
        // jedem Login, trifft aber nur beim ersten etwas an.
        await _localLeadService.ClaimUnassignedLeadsAsync();
        await _syncHistoryService.ClaimUnassignedEntriesAsync();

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
        await RefreshLookupsOnResumeAsync();
        StartAutoSyncSafely();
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
