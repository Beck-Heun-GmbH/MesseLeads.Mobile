using MesseLeads.Mobile.Models;
using SQLite;

namespace MesseLeads.Mobile.Data;

/// <summary>
/// Bringt die lokale Datenbank auf den Stand dieser App-Version.
/// </summary>
/// <remarks>
/// Frueher pruefte die App bei jedem Start einzeln, welche Spalten fehlen.
/// Fuer Spalten reicht das; einen Umbau, der Daten umrechnet oder etwas
/// entfernt, laesst sich so aber nicht sauber genau einmal ausfuehren, und
/// niemand konnte sagen, auf welchem Stand ein Geraet ist.
///
/// Jetzt traegt die Datenbank eine Versionsnummer (<c>PRAGMA user_version</c>).
/// Jede Aenderung ist ein nummerierter Schritt, der genau einmal laeuft. Ein
/// neuer Schritt kommt ans Ende von <see cref="Steps"/>; bestehende werden
/// nie geaendert, sie sind auf den Geraeten schon gelaufen.
///
/// Schritt 1 fasst alles zusammen, was es vorher gab. Er ist so geschrieben,
/// dass er auf jedem alten Stand gefahrlos laeuft - auch dort, wo ein Teil
/// davon schon erledigt war.
/// </remarks>
public static class LocalDatabaseMigrator
{
    private static readonly (int Version, Action<SQLiteConnection> Apply)[] Steps =
    [
        (1, Step1Baseline)
    ];

    public static int CurrentVersion => Steps[^1].Version;

    /// <summary>
    /// Fuehrt die fehlenden Schritte aus und liefert die Version davor.
    /// </summary>
    /// <remarks>
    /// Die Tabellen legt sqlite-net bei jedem Start an bzw. ergaenzt neue
    /// Spalten selbst; das bleibt ausserhalb der Versionierung. Eine
    /// Datenbank aus einer neueren App-Version (nach einem Zuruecksetzen auf
    /// eine aeltere) wird nicht angefasst.
    /// </remarks>
    public static int Migrate(SQLiteConnection db)
    {
        var before = db.ExecuteScalar<int>("PRAGMA user_version");

        db.CreateTable<LocalLead>();
        db.CreateTable<LocalLeadImage>();
        db.CreateTable<LocalLookupItem>();
        db.CreateTable<LocalLookupGroup>();
        db.CreateTable<LocalSyncHistory>();

        foreach (var (version, apply) in Steps)
        {
            if (version <= before)
            {
                continue;
            }

            db.RunInTransaction(() =>
            {
                apply(db);
                // PRAGMA nimmt keine Parameter; die Zahl stammt aus dem Code.
                db.Execute($"PRAGMA user_version = {version}");
            });
        }

        return before;
    }

    /// <summary>Alles, was die App vor der Versionierung bei jedem Start pruefte.</summary>
    private static void Step1Baseline(SQLiteConnection db)
    {
        EnsureColumn(db, "LocalLead", "TradeFairKey", "TEXT");
        EnsureColumn(db, "LocalLead", "OwnerKey", "TEXT");
        EnsureColumn(db, "LocalLead", "NextRetryUtc", "INTEGER");
        EnsureColumn(db, "LocalLead", "VisitDayNumber", "INTEGER");
        EnsureColumn(db, "LocalLead", "Gender", "TEXT");
        EnsureColumn(db, "LocalSyncHistory", "OwnerKey", "TEXT");
        EnsureColumn(db, "LocalSyncHistory", "LeadLocalIds", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "TradeFairKey", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "FieldType", "INTEGER");
        EnsureColumn(db, "LocalLookupItem", "Options", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "OptionA", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "OptionB", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "LabelEn", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "DescriptionEn", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "OptionsEn", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "OptionAEn", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "OptionBEn", "TEXT");
        EnsureColumn(db, "LocalLookupItem", "StartDate", "INTEGER");
        EnsureColumn(db, "LocalLookupItem", "EndDate", "INTEGER");
        EnsureColumn(db, "LocalLookupGroup", "TradeFairKey", "TEXT");
        EnsureColumn(db, "LocalLookupGroup", "IsSingleSelection", "INTEGER");
        EnsureColumn(db, "LocalLookupGroup", "LabelEn", "TEXT");
        EnsureColumn(db, "LocalLookupGroup", "DescriptionEn", "TEXT");

        // Die allgemeinen Notizen erfasst die App nicht mehr. Inhalte aus
        // frueheren Versionen sollen nicht unsichtbar auf dem Geraet liegen
        // bleiben.
        RemoveColumn(db, "LocalLead", "Notes");

        // Die Sync- und Zaehlabfragen filtern fast immer auf Besitzer und Status.
        db.Execute("CREATE INDEX IF NOT EXISTS IX_LocalLead_Owner_Status ON LocalLead (OwnerKey, SyncStatus)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_LocalLeadImage_Status ON LocalLeadImage (SyncStatus)");
    }

    private static bool HasColumn(SQLiteConnection db, string tableName, string columnName) =>
        db.GetTableInfo(tableName).Any(x => string.Equals(x.Name, columnName, StringComparison.OrdinalIgnoreCase));

    private static void EnsureColumn(SQLiteConnection db, string tableName, string columnName, string columnType)
    {
        if (!HasColumn(db, tableName, columnName))
        {
            db.Execute($"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnType}");
        }
    }

    /// <summary>
    /// Entfernt eine Spalte samt Inhalt.
    /// </summary>
    /// <remarks>
    /// DROP COLUMN kann SQLite erst ab 3.35. Scheitert es, wird wenigstens der
    /// Inhalt geleert; die leere Spalte stoert sqlite-net nicht.
    /// </remarks>
    private static void RemoveColumn(SQLiteConnection db, string tableName, string columnName)
    {
        if (!HasColumn(db, tableName, columnName))
        {
            return;
        }

        try
        {
            db.Execute($"ALTER TABLE {tableName} DROP COLUMN {columnName}");
        }
        catch (SQLiteException)
        {
            db.Execute($"UPDATE {tableName} SET {columnName} = NULL");
        }
    }
}
