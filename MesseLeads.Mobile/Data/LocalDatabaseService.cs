using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using SQLite;

namespace MesseLeads.Mobile.Data;

public sealed class LocalDatabaseService
{
    private readonly SemaphoreSlim _openGate = new(1, 1);
    private SQLiteAsyncConnection? _database;

    /// <summary>
    /// Liefert die geoeffnete und fertig migrierte Datenbank.
    /// </summary>
    /// <remarks>
    /// Frueher wurde die Verbindung schon vor den Migrationen in das Feld
    /// geschrieben. Ein zweiter Aufrufer waehrend des Starts - etwa der
    /// Auto-Sync neben dem Laden der Startseite - bekam so eine Datenbank, der
    /// noch Spalten fehlten, oder legte eine zweite Verbindung an und lief in
    /// dieselben ALTER TABLE. Die Sperre laesst genau einen oeffnen und
    /// migrieren; alle anderen warten auf das fertige Ergebnis.
    /// </remarks>
    public async Task<SQLiteAsyncConnection> GetDatabaseAsync()
    {
        if (_database is not null)
        {
            return _database;
        }

        await _openGate.WaitAsync();

        try
        {
            if (_database is not null)
            {
                return _database;
            }

            var database = await OpenAndMigrateAsync();
            _database = database;
            return database;
        }
        finally
        {
            _openGate.Release();
        }
    }

    private static async Task<SQLiteAsyncConnection> OpenAndMigrateAsync()
    {
        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "messeleads_local.db3");

        var database = new SQLiteAsyncConnection(
            dbPath,
            SQLiteOpenFlags.ReadWrite |
            SQLiteOpenFlags.Create |
            SQLiteOpenFlags.SharedCache);

        await database.CreateTableAsync<LocalLead>();

        // Leads sind personenbezogene Daten und gehoeren nicht in die
        // Geraetesicherung (unter Android regelt das das Manifest).
        BackupExclusion.Exclude(dbPath);
        await database.CreateTableAsync<LocalLeadImage>();
        await database.CreateTableAsync<LocalLookupItem>();
        await database.CreateTableAsync<LocalLookupGroup>();
        await database.CreateTableAsync<LocalSyncHistory>();
        await EnsureColumnAsync(database, "LocalLead", "TradeFairKey", "TEXT");
        await EnsureColumnAsync(database, "LocalLead", "OwnerKey", "TEXT");
        await EnsureColumnAsync(database, "LocalLead", "NextRetryUtc", "INTEGER");
        await EnsureColumnAsync(database, "LocalLead", "VisitDayNumber", "INTEGER");
        await EnsureColumnAsync(database, "LocalLead", "Gender", "TEXT");
        await EnsureColumnAsync(database, "LocalSyncHistory", "OwnerKey", "TEXT");
        await EnsureColumnAsync(database, "LocalSyncHistory", "LeadLocalIds", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "TradeFairKey", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "FieldType", "INTEGER");
        await EnsureColumnAsync(database, "LocalLookupItem", "Options", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "OptionA", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "OptionB", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "LabelEn", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "DescriptionEn", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "OptionsEn", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "OptionAEn", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "OptionBEn", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupItem", "StartDate", "INTEGER");
        await EnsureColumnAsync(database, "LocalLookupItem", "EndDate", "INTEGER");
        await EnsureColumnAsync(database, "LocalLookupGroup", "TradeFairKey", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupGroup", "IsSingleSelection", "INTEGER");
        await EnsureColumnAsync(database, "LocalLookupGroup", "LabelEn", "TEXT");
        await EnsureColumnAsync(database, "LocalLookupGroup", "DescriptionEn", "TEXT");

        // Die allgemeinen Notizen erfasst die App nicht mehr. Inhalte aus
        // frueheren Versionen sollen nicht unsichtbar auf dem Geraet liegen
        // bleiben.
        await RemoveColumnAsync(database, "LocalLead", "Notes");

        // Die Sync- und Zaehlabfragen filtern fast immer auf Besitzer und Status.
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS IX_LocalLead_Owner_Status ON LocalLead (OwnerKey, SyncStatus)");
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS IX_LocalLeadImage_Status ON LocalLeadImage (SyncStatus)");

        return database;
    }

    private static async Task EnsureColumnAsync(
        SQLiteAsyncConnection database,
        string tableName,
        string columnName,
        string columnType)
    {
        var columns = await database.QueryAsync<TableColumnInfo>($"PRAGMA table_info({tableName})");

        if (columns.Any(x => string.Equals(x.Name, columnName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        await database.ExecuteAsync($"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnType}");
    }

    /// <summary>
    /// Entfernt eine Spalte samt Inhalt.
    /// </summary>
    /// <remarks>
    /// DROP COLUMN kann SQLite erst ab 3.35. Scheitert es, wird wenigstens der
    /// Inhalt geleert; die leere Spalte stoert sqlite-net nicht.
    /// </remarks>
    private static async Task RemoveColumnAsync(
        SQLiteAsyncConnection database,
        string tableName,
        string columnName)
    {
        var columns = await database.QueryAsync<TableColumnInfo>($"PRAGMA table_info({tableName})");

        if (!columns.Any(x => string.Equals(x.Name, columnName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        try
        {
            await database.ExecuteAsync($"ALTER TABLE {tableName} DROP COLUMN {columnName}");
        }
        catch (SQLiteException)
        {
            await database.ExecuteAsync($"UPDATE {tableName} SET {columnName} = NULL");
        }
    }

    private sealed class TableColumnInfo
    {
        [Column("name")]
        public string Name { get; set; } = "";
    }
}
