using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;
using SQLite;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Prueft die Abfragen der Startseite gegen eine echte SQLite-Datenbank.
/// </summary>
public sealed class LeadStatsSqlTests : IDisposable
{
    private const string Owner = "id:1";
    private static readonly DateTime TodayStartUtc = new(2026, 12, 9, 23, 0, 0, DateTimeKind.Utc);

    private readonly string _path = Path.Combine(
        Path.GetTempPath(),
        $"messeleads-statssql-{Guid.NewGuid():N}.db3");

    private readonly SQLiteConnection _db;

    public LeadStatsSqlTests()
    {
        _db = new SQLiteConnection(_path);
        _db.CreateTable<LocalLead>();
        _db.CreateTable<LocalLeadImage>();
    }

    private LocalLead Insert(string status, DateTime createdUtc, string? fair = "fair-a", string owner = Owner,
        int retries = 0, string? error = null)
    {
        var lead = new LocalLead
        {
            LocalId = Guid.NewGuid(),
            OwnerKey = owner,
            SyncStatus = status,
            CreatedUtc = createdUtc,
            UpdatedUtc = createdUtc,
            TradeFairKey = fair,
            SyncRetryCount = retries,
            LastSyncError = error
        };

        _db.Insert(lead);
        return lead;
    }

    [Fact]
    public void Heute_ZaehltAbgeschlosseneLeadsAbTagesbeginn()
    {
        Insert("Synced", TodayStartUtc.AddHours(1));
        Insert("PendingUpload", TodayStartUtc);
        Insert("Draft", TodayStartUtc.AddHours(2));
        Insert("Synced", TodayStartUtc.AddTicks(-1));
        Insert("Synced", TodayStartUtc.AddHours(1), owner: "id:2");

        Assert.Equal(2, _db.ExecuteScalar<int>(LeadStatsSql.CountCapturedSince, Owner, TodayStartUtc));
    }

    [Fact]
    public void Messe_UndEntwuerfe()
    {
        Insert("Synced", TodayStartUtc.AddDays(-1));
        Insert("PendingUpdate", TodayStartUtc);
        Insert("Synced", TodayStartUtc, fair: "fair-b");
        Insert("Draft", TodayStartUtc);
        Insert("Draft", TodayStartUtc, fair: null);

        Assert.Equal(2, _db.ExecuteScalar<int>(LeadStatsSql.CountCapturedForTradeFair, Owner, "fair-a"));
        Assert.Equal(2, _db.ExecuteScalar<int>(LeadStatsSql.CountDrafts, Owner));
    }

    [Fact]
    public void Fehlgeschlagen_NurOffeneMitFehlversuch()
    {
        Insert("PendingUpload", TodayStartUtc, retries: 2, error: "alt");
        var newest = Insert("PendingUpdate", TodayStartUtc.AddHours(1), retries: 1, error: "Server nicht erreichbar");
        Insert("PendingUpload", TodayStartUtc);
        Insert("Synced", TodayStartUtc, retries: 0);
        Insert("PendingUpload", TodayStartUtc, owner: "id:2", retries: 3, error: "fremd");

        var lead = Insert("PendingUpload", TodayStartUtc);
        _db.Insert(new LocalLeadImage
        {
            LocalImageId = Guid.NewGuid(),
            LeadLocalId = lead.LocalId,
            SyncStatus = "Pending",
            SyncRetryCount = 1,
            LastSyncError = "Foto abgelehnt"
        });

        Assert.Equal(2, _db.ExecuteScalar<int>(LeadStatsSql.CountFailedLeads, Owner));
        Assert.Equal(1, _db.ExecuteScalar<int>(LeadStatsSql.CountFailedImages, Owner));
        Assert.Equal(newest.LastSyncError, _db.ExecuteScalar<string>(LeadStatsSql.LatestLeadError, Owner));
        Assert.Equal("Foto abgelehnt", _db.ExecuteScalar<string>(LeadStatsSql.LatestImageError, Owner));
    }

    [Fact]
    public void OhneFehler_KeinFehlertext()
    {
        Insert("PendingUpload", TodayStartUtc);

        Assert.Null(_db.ExecuteScalar<string>(LeadStatsSql.LatestLeadError, Owner));
    }

    public void Dispose()
    {
        _db.Dispose();
        File.Delete(_path);
    }
}
