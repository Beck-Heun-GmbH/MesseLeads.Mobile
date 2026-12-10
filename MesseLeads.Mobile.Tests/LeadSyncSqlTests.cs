using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;
using SQLite;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Prueft die Statusaenderungen der Synchronisation gegen eine echte SQLite-Datenbank.
/// </summary>
/// <remarks>
/// Kern ist der Vergleich auf <c>UpdatedUtc</c>: Er funktioniert nur, wenn
/// sqlite-net ein <see cref="DateTime"/> als Parameter genauso bindet, wie es
/// es beim Einfuegen gespeichert hat.
/// </remarks>
public sealed class LeadSyncSqlTests : IDisposable
{
    private readonly string _path = Path.Combine(
        Path.GetTempPath(),
        $"messeleads-syncsql-{Guid.NewGuid():N}.db3");

    private readonly SQLiteConnection _db;

    public LeadSyncSqlTests()
    {
        _db = new SQLiteConnection(_path);
        _db.CreateTable<LocalLead>();
    }

    private LocalLead InsertPending()
    {
        var lead = new LocalLead
        {
            LocalId = Guid.NewGuid(),
            SyncStatus = "PendingUpload",
            CreatedUtc = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc),
            UpdatedUtc = new DateTime(2026, 12, 10, 8, 15, 3, 123, DateTimeKind.Utc).AddTicks(4567),
            FirstName = "Vorher",
            SyncRetryCount = 2,
            LastSyncError = "alt"
        };

        _db.Insert(lead);

        // So, wie der Lauf ihn liest.
        return _db.Find<LocalLead>(lead.LocalId);
    }

    [Fact]
    public void MarkSynced_UnveraenderterLead_WirdSynced()
    {
        var lead = InsertPending();

        _db.Execute(LeadSyncSql.MarkSynced, 42, lead.UpdatedUtc, DateTime.UtcNow, null, null, lead.LocalId);

        var stored = _db.Find<LocalLead>(lead.LocalId);
        Assert.Equal("Synced", stored.SyncStatus);
        Assert.Equal(42, stored.ServerId);
        Assert.Equal(0, stored.SyncRetryCount);
        Assert.Null(stored.LastSyncError);
    }

    [Fact]
    public void MarkSynced_ZwischenzeitlichGespeichert_BehaeltAenderungUndBleibtOffen()
    {
        var readBySync = InsertPending();

        // Der Benutzer speichert, waehrend der Upload laeuft.
        var edited = _db.Find<LocalLead>(readBySync.LocalId);
        edited.FirstName = "Nachher";
        edited.UpdatedUtc = readBySync.UpdatedUtc.AddSeconds(5);
        _db.Update(edited);

        _db.Execute(LeadSyncSql.MarkSynced, 42, readBySync.UpdatedUtc, DateTime.UtcNow, null, null, readBySync.LocalId);

        var stored = _db.Find<LocalLead>(readBySync.LocalId);
        Assert.Equal("Nachher", stored.FirstName);
        Assert.Equal("PendingUpdate", stored.SyncStatus);
        Assert.Equal(42, stored.ServerId);
    }

    [Fact]
    public void MarkSynced_OhneMesseVomServer_BehaeltLokaleMesse()
    {
        var lead = InsertPending();
        _db.Execute("UPDATE LocalLead SET TradeFairKey = 'M1', TradeFair = 'Messe' WHERE LocalId = ?", lead.LocalId);

        _db.Execute(LeadSyncSql.MarkSynced, 42, lead.UpdatedUtc, DateTime.UtcNow, null, null, lead.LocalId);

        var stored = _db.Find<LocalLead>(lead.LocalId);
        Assert.Equal("M1", stored.TradeFairKey);
        Assert.Equal("Messe", stored.TradeFair);
    }

    [Fact]
    public void MarkSyncFailed_UnveraenderterLead_SetztWartezeit()
    {
        var lead = InsertPending();
        var next = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);

        _db.Execute(LeadSyncSql.MarkSyncFailed, 3, "Fehler", lead.UpdatedUtc, next, lead.LocalId);

        var stored = _db.Find<LocalLead>(lead.LocalId);
        Assert.Equal(3, stored.SyncRetryCount);
        Assert.Equal("Fehler", stored.LastSyncError);
        Assert.Equal(next, stored.NextRetryUtc);
        Assert.Equal("PendingUpload", stored.SyncStatus);
    }

    [Fact]
    public void MarkSyncFailed_ZwischenzeitlichGespeichert_BehaeltAenderungOhneWartezeit()
    {
        var readBySync = InsertPending();

        var edited = _db.Find<LocalLead>(readBySync.LocalId);
        edited.FirstName = "Korrigiert";
        edited.UpdatedUtc = readBySync.UpdatedUtc.AddSeconds(5);
        _db.Update(edited);

        _db.Execute(
            LeadSyncSql.MarkSyncFailed,
            3,
            "Fehler",
            readBySync.UpdatedUtc,
            new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc),
            readBySync.LocalId);

        var stored = _db.Find<LocalLead>(readBySync.LocalId);
        Assert.Equal("Korrigiert", stored.FirstName);
        Assert.Null(stored.NextRetryUtc);
    }

    public void Dispose()
    {
        _db.Dispose();

        try
        {
            File.Delete(_path);
        }
        catch (IOException)
        {
        }
    }
}
