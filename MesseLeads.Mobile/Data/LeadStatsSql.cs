namespace MesseLeads.Mobile.Data;

/// <summary>
/// Abfragen fuer die Zaehler und den Fehlerhinweis der Startseite.
/// </summary>
/// <remarks>
/// Als Konstanten, damit die Tests sie gegen eine echte SQLite-Datenbank
/// pruefen koennen. Ein Entwurf zaehlt nicht als erfasster Lead: Er ist noch
/// nicht abgeschlossen und steht in der eigenen Zahl "Entwuerfe".
/// </remarks>
public static class LeadStatsSql
{
    /// <summary>Parameter: OwnerKey, Beginn des Tages in UTC.</summary>
    public const string CountCapturedSince =
        """
        SELECT COUNT(*)
        FROM LocalLead
        WHERE OwnerKey = ?
          AND SyncStatus <> 'Draft'
          AND CreatedUtc >= ?
        """;

    /// <summary>Parameter: OwnerKey, Messe-Schluessel.</summary>
    public const string CountCapturedForTradeFair =
        """
        SELECT COUNT(*)
        FROM LocalLead
        WHERE OwnerKey = ?
          AND SyncStatus <> 'Draft'
          AND TradeFairKey = ?
        """;

    /// <summary>Parameter: OwnerKey.</summary>
    public const string CountDrafts =
        """
        SELECT COUNT(*)
        FROM LocalLead
        WHERE OwnerKey = ?
          AND SyncStatus = 'Draft'
        """;

    /// <summary>
    /// Offene Leads, deren letzter Upload scheiterte. Parameter: OwnerKey.
    /// </summary>
    public const string CountFailedLeads =
        """
        SELECT COUNT(*)
        FROM LocalLead
        WHERE OwnerKey = ?
          AND (SyncStatus = 'PendingUpload' OR SyncStatus = 'PendingUpdate')
          AND SyncRetryCount > 0
        """;

    /// <summary>
    /// Offene Fotos, deren letzter Upload scheiterte - mit derselben
    /// Abgrenzung wie der Zaehler der offenen Uploads. Parameter: OwnerKey.
    /// </summary>
    public const string CountFailedImages =
        """
        SELECT COUNT(*)
        FROM LocalLeadImage AS i
        INNER JOIN LocalLead AS l ON l.LocalId = i.LeadLocalId
        WHERE i.SyncStatus = 'Pending'
          AND i.SyncRetryCount > 0
          AND l.OwnerKey = ?
          AND (l.SyncStatus = 'PendingUpload'
               OR l.SyncStatus = 'PendingUpdate'
               OR l.ServerId IS NOT NULL)
        """;

    /// <summary>
    /// Fehlertext des zuletzt geaenderten gescheiterten Leads. Parameter: OwnerKey.
    /// </summary>
    public const string LatestLeadError =
        """
        SELECT LastSyncError
        FROM LocalLead
        WHERE OwnerKey = ?
          AND (SyncStatus = 'PendingUpload' OR SyncStatus = 'PendingUpdate')
          AND SyncRetryCount > 0
          AND LastSyncError IS NOT NULL
          AND LastSyncError <> ''
        ORDER BY UpdatedUtc DESC
        LIMIT 1
        """;

    /// <summary>
    /// Fehlertext eines gescheiterten Fotos, falls kein Lead einen hat.
    /// Parameter: OwnerKey.
    /// </summary>
    public const string LatestImageError =
        """
        SELECT i.LastSyncError
        FROM LocalLeadImage AS i
        INNER JOIN LocalLead AS l ON l.LocalId = i.LeadLocalId
        WHERE i.SyncStatus = 'Pending'
          AND i.SyncRetryCount > 0
          AND i.LastSyncError IS NOT NULL
          AND i.LastSyncError <> ''
          AND l.OwnerKey = ?
        LIMIT 1
        """;
}
