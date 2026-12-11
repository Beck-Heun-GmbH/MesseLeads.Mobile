using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;
using SQLite;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Prueft die versionierte Migration gegen echte SQLite-Dateien.
/// </summary>
public sealed class LocalDatabaseMigratorTests : IDisposable
{
    private readonly string _path = Path.Combine(
        Path.GetTempPath(),
        $"messeleads-migrator-{Guid.NewGuid():N}.db3");

    private readonly SQLiteConnection _db;

    public LocalDatabaseMigratorTests()
    {
        _db = new SQLiteConnection(_path);
    }

    private int Version => _db.ExecuteScalar<int>("PRAGMA user_version");

    private bool HasColumn(string table, string column) =>
        _db.GetTableInfo(table).Any(x => string.Equals(x.Name, column, StringComparison.OrdinalIgnoreCase));

    private bool HasIndex(string name) =>
        _db.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = ?", name) == 1;

    [Fact]
    public void NeueDatenbank_BekommtAktuelleVersion()
    {
        var before = LocalDatabaseMigrator.Migrate(_db);

        Assert.Equal(0, before);
        Assert.Equal(LocalDatabaseMigrator.CurrentVersion, Version);
        Assert.True(HasColumn("LocalLead", "OwnerKey"));
        Assert.True(HasColumn("LocalLookupItem", "OptionBEn"));
        Assert.True(HasIndex("IX_LocalLead_Owner_Status"));
        Assert.True(HasIndex("IX_LocalLeadImage_Status"));
    }

    [Fact]
    public void AlterStand_WirdNachgezogen_DatenBleiben_NotizenVerschwinden()
    {
        // Ein Geraet mit einer alten App-Version: wenige Spalten, Notizen.
        _db.Execute("""
            CREATE TABLE LocalLead (
                LocalId varchar(36) PRIMARY KEY NOT NULL,
                SyncStatus varchar,
                FirstName varchar,
                Notes varchar)
            """);
        _db.Execute("INSERT INTO LocalLead (LocalId, SyncStatus, FirstName, Notes) VALUES (?, 'Draft', 'Vorname', 'alt')",
            Guid.NewGuid().ToString());

        LocalDatabaseMigrator.Migrate(_db);

        Assert.Equal(LocalDatabaseMigrator.CurrentVersion, Version);
        Assert.True(HasColumn("LocalLead", "OwnerKey"));
        Assert.True(HasColumn("LocalLead", "Gender"));
        Assert.Equal("Vorname", _db.ExecuteScalar<string>("SELECT FirstName FROM LocalLead"));

        if (HasColumn("LocalLead", "Notes"))
        {
            Assert.Null(_db.ExecuteScalar<string>("SELECT Notes FROM LocalLead"));
        }
    }

    [Fact]
    public void ZweiterStart_LaesstSchritteAus()
    {
        LocalDatabaseMigrator.Migrate(_db);

        // Ein Index, den Schritt 1 anlegt, wird entfernt. Liefe Schritt 1
        // erneut, waere er wieder da.
        _db.Execute("DROP INDEX IX_LocalLeadImage_Status");

        var before = LocalDatabaseMigrator.Migrate(_db);

        Assert.Equal(LocalDatabaseMigrator.CurrentVersion, before);
        Assert.False(HasIndex("IX_LocalLeadImage_Status"));
    }

    [Fact]
    public void NeuereVersion_WirdNichtZurueckgesetzt()
    {
        _db.Execute("PRAGMA user_version = 99");

        LocalDatabaseMigrator.Migrate(_db);

        Assert.Equal(99, Version);
    }

    public void Dispose()
    {
        _db.Dispose();
        File.Delete(_path);
    }
}
