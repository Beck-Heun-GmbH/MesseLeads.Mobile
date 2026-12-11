using System.Diagnostics;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Merkt sich, wann zuletzt jemand den Bildschirm beruehrt hat.
/// </summary>
/// <remarks>
/// Die Beruehrungen melden die Plattformen selbst (iOS: Fenster-Gesten,
/// Android: <c>MainActivity.DispatchTouchEvent</c>). Weil das bei jedem
/// Wischen passiert, landet der Zeitpunkt hoechstens einmal pro Minute im
/// Schluesselbund. Eine Minute Ungenauigkeit bei vier Stunden spielt keine Rolle.
/// </remarks>
public sealed class UserActivityTracker
{
    private static readonly TimeSpan PersistInterval = TimeSpan.FromMinutes(1);

    private readonly AuthSessionService _sessionService;
    private readonly Func<DateTime> _utcNow;
    private DateTime _lastTouchUtc = DateTime.MinValue;
    private DateTime _lastPersistedUtc = DateTime.MinValue;

    public UserActivityTracker(AuthSessionService sessionService)
        : this(sessionService, () => DateTime.UtcNow)
    {
    }

    public UserActivityTracker(AuthSessionService sessionService, Func<DateTime> utcNow)
    {
        _sessionService = sessionService;
        _utcNow = utcNow;
        Current = this;
    }

    /// <summary>Fuer die Plattform-Haken, die keinen Zugriff auf DI haben.</summary>
    public static UserActivityTracker? Current { get; private set; }

    public void Touch()
    {
        _lastTouchUtc = _utcNow();

        if (_lastTouchUtc - _lastPersistedUtc >= PersistInterval)
        {
            _ = FlushAsync();
        }
    }

    /// <summary>
    /// Schreibt die letzte Beruehrung sofort weg - vor dem Wechsel in den
    /// Hintergrund und bevor der Ablauf geprueft wird.
    /// </summary>
    public async Task FlushAsync()
    {
        var touched = _lastTouchUtc;
        if (touched <= _lastPersistedUtc)
        {
            return;
        }

        _lastPersistedUtc = touched;

        try
        {
            // Eine schon abgelaufene Sitzung darf eine Beruehrung nicht
            // wiederbeleben - etwa der Tipp auf "Erneut anmelden".
            if (await _sessionService.IsUnlockedAsync())
            {
                await _sessionService.RecordActivityAsync(touched);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Bedienung konnte nicht vermerkt werden: " + ex);
        }
    }
}
