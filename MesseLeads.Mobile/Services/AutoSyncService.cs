using System.Diagnostics;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Schickt offene Leads von allein raus, sobald es wieder geht.
/// </summary>
/// <remarks>
/// Der Normalfall auf einer Messe: In der Halle ist kein Netz, die Leads
/// sammeln sich lokal, und draussen vor der Tuer waere alles da. Bisher
/// musste der Benutzer das selbst bemerken und auf "Synchronisieren" tippen.
/// Tat er es nicht, lagen die Leads abends immer noch auf dem Geraet.
///
/// Zwei Ausloeser: Die App kommt wieder nach vorne, oder das Geraet meldet
/// eine Verbindung. Beides kommt haeufig und ungefragt, deshalb die Bremsen
/// weiter unten - ein automatischer Lauf darf nie zur Dauerlast werden.
/// </remarks>
public sealed class AutoSyncService : IDisposable
{
    /// <summary>
    /// Mindestabstand zwischen zwei automatischen Laeufen.
    /// </summary>
    /// <remarks>
    /// <see cref="Connectivity.ConnectivityChanged"/> feuert beim Wechsel
    /// zwischen Funkzellen und WLANs mehrfach hintereinander. Ohne Abstand
    /// haette jeder Schwenk einen eigenen Lauf zur Folge.
    /// </remarks>
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Wartezeit, bevor nach gemeldeter Verbindung losgelegt wird.
    /// </summary>
    /// <remarks>
    /// Direkt nach dem Ereignis steht die Verbindung oft noch nicht wirklich.
    /// Ein paar Sekunden ersparen einen Lauf, der sofort wieder scheitert.
    /// </remarks>
    private static readonly TimeSpan ConnectionSettleDelay = TimeSpan.FromSeconds(5);

    private readonly AuthSessionService _sessionService;
    private readonly LocalLeadService _localLeadService;
    private readonly LeadSyncService _leadSyncService;
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly AppLoginService _loginService;
    private readonly SharedDeviceUploadService _sharedDeviceUploads;

    private readonly SemaphoreSlim _gate = new(1, 1);

    private DateTime _lastRunUtc = DateTime.MinValue;
    private bool _subscribed;

    public AutoSyncService(
        AuthSessionService sessionService,
        LocalLeadService localLeadService,
        LeadSyncService leadSyncService,
        TradeFairSelectionService tradeFairSelectionService,
        AppLoginService loginService,
        SharedDeviceUploadService sharedDeviceUploads)
    {
        _sharedDeviceUploads = sharedDeviceUploads;
        _sessionService = sessionService;
        _localLeadService = localLeadService;
        _leadSyncService = leadSyncService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _loginService = loginService;
    }

    /// <summary>
    /// Beginnt, auf Verbindungswechsel zu horchen.
    /// </summary>
    /// <remarks>
    /// Das An- und Abmelden laeuft ueber den Hauptthread. Die
    /// Plattformimplementierung richtet dabei einen Beobachter auf
    /// Systemdiensten ein; unter iOS ist das von einem Hintergrundthread aus
    /// nicht zulaessig und beendet im Zweifel den Prozess, statt eine
    /// auffangbare Ausnahme zu werfen.
    /// </remarks>
    public void Start()
    {
        if (_subscribed)
        {
            return;
        }

        _subscribed = true;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
            }
            catch (Exception ex)
            {
                // Ohne Ereignis bleibt der Abgleich beim Fortsetzen der App und
                // der Knopf auf der Sync-Seite. Kein Grund, den Start zu kippen.
                _subscribed = false;
                Debug.WriteLine("Verbindungsüberwachung nicht verfügbar: " + ex);
            }
        });
    }

    /// <summary>
    /// Anlass "App kommt wieder nach vorne".
    /// </summary>
    public void TriggerOnResume()
    {
        _ = RunIfSensibleAsync(LeadSyncTrigger.AppStart, TimeSpan.Zero);
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        if (e.NetworkAccess != NetworkAccess.Internet)
        {
            return;
        }

        _ = RunIfSensibleAsync(LeadSyncTrigger.Network, ConnectionSettleDelay);
    }

    private async Task RunIfSensibleAsync(string trigger, TimeSpan delay)
    {
        // Nicht blockierend: Laeuft schon einer, ist dieser Anlass erledigt.
        if (!await _gate.WaitAsync(0))
        {
            return;
        }

        try
        {
            if (DateTime.UtcNow - _lastRunUtc < MinimumInterval)
            {
                return;
            }

            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay);
            }

            // Wer ohne Netz hereingekommen ist, hat kein Token. Jetzt ist
            // Verbindung da - also zuerst eine richtige Sitzung holen, sonst
            // bliebe der Abgleich bis zum naechsten App-Start liegen. Geht
            // nur mit Geraete-Token; ohne eines bleibt es beim Passwort.
            await TryRestoreServerSessionAsync();

            if (await ShouldRunAsync())
            {
                _lastRunUtc = DateTime.UtcNow;

                var result = await _leadSyncService.SyncPendingAsync(
                    trigger,
                    automatic: true);

                Debug.WriteLine($"Automatischer Abgleich ({trigger}): {result.Message}");
            }

            // Geteiltes Geraet: die Leads der Kollegen, jeweils in deren Namen.
            var others = await _sharedDeviceUploads.UploadOtherUsersAsync();
            if (others > 0)
            {
                Debug.WriteLine($"Leads anderer Benutzer hochgeladen: {others}");
            }
        }
        catch (Exception ex)
        {
            // Ein automatischer Lauf meldet sich nie beim Benutzer. Was
            // schiefging, steht im Verlauf und am Lead selbst.
            Debug.WriteLine("Automatischer Abgleich fehlgeschlagen: " + ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Holt nach, was ohne Netz nicht ging: aus der Offline-Sitzung wieder
    /// eine echte machen.
    /// </summary>
    /// <remarks>
    /// Scheitert still. Ein automatischer Lauf meldet sich nie beim Benutzer,
    /// und ohne Sitzung faellt gleich darauf ohnehin die Entscheidung, gar
    /// nicht erst zu laufen.
    /// </remarks>
    private async Task TryRestoreServerSessionAsync()
    {
        try
        {
            await _loginService.TryRestoreServerSessionAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Sitzung konnte vor dem Abgleich nicht erneuert werden: " + ex);
        }
    }

    /// <summary>
    /// Prueft, ob ein Lauf ueberhaupt etwas bewirken kann.
    /// </summary>
    /// <remarks>
    /// Ohne gueltige Sitzung fehlt das Token, ohne gewaehlte Messe ist die
    /// App noch gar nicht eingerichtet, und ohne faellige Leads gaebe es nur
    /// einen leeren Eintrag im Verlauf.
    /// </remarks>
    private async Task<bool> ShouldRunAsync()
    {
        if (!await _sessionService.HasValidSessionAsync() ||
            await _sessionService.MustChangePasswordAsync() ||
            !await _tradeFairSelectionService.HasSelectionAsync())
        {
            return false;
        }

        var due = await _localLeadService.GetPendingSyncAsync(respectBackoff: true);

        if (due.Count > 0)
        {
            return true;
        }

        // Leads koennen durch sein, waehrend ihre Fotos noch offen sind. Nur
        // Fotos, deren Wartezeit abgelaufen ist - sonst loeste ein Foto, das
        // der Server dauerhaft ablehnt, alle zwei Minuten einen Lauf aus.
        return await _localLeadService.CountDueImagesAsync(DateTime.UtcNow) > 0;
    }

    public void Dispose()
    {
        if (!_subscribed)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Verbindungsüberwachung konnte nicht gelöst werden: " + ex);
            }
        });

        _subscribed = false;
    }
}
