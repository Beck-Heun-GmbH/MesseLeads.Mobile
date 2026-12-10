namespace MesseLeads.Mobile.Data;

/// <summary>
/// Die Statusaenderungen der Synchronisation an einem Lead.
/// </summary>
/// <remarks>
/// Eigene Datei, damit die Tests genau diese Anweisungen gegen eine echte
/// SQLite-Datenbank pruefen koennen - ohne den Dienst mit seinen
/// MAUI-Abhaengigkeiten.
///
/// Beide schreiben nur die Spalten der Synchronisation und vergleichen
/// <c>UpdatedUtc</c> mit dem Stand, den der Lauf gelesen hat. Hat der Benutzer
/// den Lead inzwischen gespeichert, bleibt seine Aenderung erhalten und der
/// Lead offen.
/// </remarks>
public static class LeadSyncSql
{
    /// <summary>
    /// Parameter: ServerId, gelesenes UpdatedUtc, LastSyncedUtc, TradeFairKey,
    /// TradeFair, LocalId.
    /// </summary>
    public const string MarkSynced =
        """
        UPDATE LocalLead
        SET ServerId = ?,
            SyncStatus = CASE WHEN UpdatedUtc = ? THEN 'Synced' ELSE 'PendingUpdate' END,
            LastSyncError = NULL,
            LastSyncedUtc = ?,
            NextRetryUtc = NULL,
            SyncRetryCount = 0,
            TradeFairKey = COALESCE(?, TradeFairKey),
            TradeFair = COALESCE(?, TradeFair)
        WHERE LocalId = ?
        """;

    /// <summary>
    /// Parameter: SyncRetryCount, LastSyncError, gelesenes UpdatedUtc,
    /// NextRetryUtc, LocalId.
    /// </summary>
    public const string MarkSyncFailed =
        """
        UPDATE LocalLead
        SET SyncRetryCount = ?,
            LastSyncError = ?,
            NextRetryUtc = CASE WHEN UpdatedUtc = ? THEN ? ELSE NULL END
        WHERE LocalId = ?
        """;
}
