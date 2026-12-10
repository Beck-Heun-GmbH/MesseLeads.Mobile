using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using SQLite;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Data;

public sealed class LocalDatabaseService
{
    private readonly SemaphoreSlim _openGate = new(1, 1);
    private readonly IAppPaths _paths;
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
    public LocalDatabaseService(IAppPaths paths)
    {
        _paths = paths;
    }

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

    private async Task<SQLiteAsyncConnection> OpenAndMigrateAsync()
    {
        var dbPath = Path.Combine(_paths.DataDirectory, "messeleads_local.db3");

        var database = new SQLiteAsyncConnection(
            dbPath,
            SQLiteOpenFlags.ReadWrite |
            SQLiteOpenFlags.Create |
            SQLiteOpenFlags.SharedCache);

        // Die Migration laeuft auf der synchronen Verbindung, damit dieselben
        // Schritte in den Tests gegen eine echte Datenbank pruefbar sind.
        // Die Sperre haelt die asynchronen Zugriffe so lange fern.
        await Task.Run(() =>
        {
            var connection = database.GetConnection();

            using (connection.Lock())
            {
                LocalDatabaseMigrator.Migrate(connection);
            }
        });

        // Leads sind personenbezogene Daten und gehoeren nicht in die
        // Geraetesicherung (unter Android regelt das das Manifest).
        BackupExclusion.Exclude(dbPath);

        return database;
    }
}
