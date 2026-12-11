namespace MesseLeads.Mobile.Services;

public enum LeadSaveNotificationKind
{
    Syncing,
    Synced,
    PartiallySynced,
    LocalOnly
}

public sealed record LeadSaveNotification(LeadSaveNotificationKind Kind);

public static class LeadSaveNotificationState
{
    private static LeadSaveNotification? _pendingNotification;
    public static event Action<LeadSaveNotification>? Published;

    public static void Set(LeadSaveNotificationKind kind)
    {
        _pendingNotification = new LeadSaveNotification(kind);
    }

    /// <remarks>
    /// Bleibt zusaetzlich liegen, bis die Startseite sie abholt. Ist sie gerade
    /// nicht angemeldet - etwa weil der Benutzer schon in die Entwuerfe
    /// gewechselt ist -, sieht er das Ergebnis beim Zurueckkehren.
    /// </remarks>
    public static void Publish(LeadSaveNotificationKind kind)
    {
        var notification = new LeadSaveNotification(kind);
        _pendingNotification = notification;
        Published?.Invoke(notification);
    }

    public static LeadSaveNotification? Consume()
    {
        var notification = _pendingNotification;
        _pendingNotification = null;
        return notification;
    }
}
