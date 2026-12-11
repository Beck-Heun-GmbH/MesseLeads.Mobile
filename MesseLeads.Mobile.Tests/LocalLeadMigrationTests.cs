using MesseLeads.Mobile.Models;
using SQLite;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Prueft das Nachziehen des Schemas auf einer Datenbank, die es schon gibt.
/// </summary>
/// <remarks>
/// Eine Neuinstallation legt die Tabelle fertig an und merkt von einer
/// fehlerhaften Migration nichts. Auf dem Geraet eines Benutzers liegt
/// dagegen eine Datenbank aus der Vorversion - und genau dort faellt es auf,
/// wenn eine neue Spalte nicht sauber nachgezogen wird.
/// </remarks>
public sealed class LocalLeadMigrationTests : IDisposable
{
    private readonly string _path = Path.Combine(
        Path.GetTempPath(),
        $"messeleads-migration-{Guid.NewGuid():N}.db3");

    /// <summary>
    /// Das Schema vor der Einfuehrung von <c>NextRetryUtc</c>.
    /// </summary>
    private const string PreviousSchema =
        """
        CREATE TABLE LocalLead (
            LocalId varchar PRIMARY KEY NOT NULL,
            ServerId integer,
            SyncStatus varchar,
            SyncRetryCount integer,
            LastSyncError varchar,
            CreatedUtc bigint,
            UpdatedUtc bigint,
            LastSyncedUtc bigint,
            FirstName varchar,
            LastName varchar,
            Company varchar,
            JobTitle varchar,
            Email varchar,
            Phone varchar,
            Mobile varchar,
            Street varchar,
            ZipCode varchar,
            City varchar,
            Country varchar,
            Website varchar,
            TradeFairKey varchar,
            TradeFair varchar,
            VisitDay varchar,
            OwnerUser varchar,
            OwnerKey varchar,
            WantsNewsletter integer,
            Notes varchar,
            FollowUpNotes varchar,
            SelectionsJson varchar
        )
        """;

    [Fact]
    public void CreateTable_AufAltemSchema_ZiehtNextRetryUtcNach()
    {
        var localId = Guid.NewGuid();

        using (var old = new SQLiteConnection(_path))
        {
            old.Execute(PreviousSchema);
            old.Execute(
                "INSERT INTO LocalLead (LocalId, SyncStatus, Company, SyncRetryCount, SelectionsJson) VALUES (?, ?, ?, ?, ?)",
                localId.ToString(),
                "PendingUpload",
                "Beck+Heun GmbH",
                2,
                "[]");
        }

        using var upgraded = new SQLiteConnection(_path);
        upgraded.CreateTable<LocalLead>();

        var lead = upgraded.Table<LocalLead>().Single();

        Assert.Equal(localId, lead.LocalId);
        Assert.Equal("Beck+Heun GmbH", lead.Company);
        Assert.Equal("PendingUpload", lead.SyncStatus);
        Assert.Equal(2, lead.SyncRetryCount);

        // Der Altbestand hat keine Sperre und ist damit sofort faellig.
        Assert.Null(lead.NextRetryUtc);
        Assert.True(SyncBackoff.IsDue(lead.NextRetryUtc, DateTime.UtcNow));
        Assert.Null(lead.FollowUpDate);
        Assert.Null(lead.FollowUpTime);
        Assert.Null(lead.FollowUpDurationMinutes);
    }

    [Fact]
    public void CreateTable_AufAltemSchema_ErlaubtSchreibenUndLesenDerNeuenSpalte()
    {
        using (var old = new SQLiteConnection(_path))
        {
            old.Execute(PreviousSchema);
        }

        using var upgraded = new SQLiteConnection(_path);
        upgraded.CreateTable<LocalLead>();

        var expected = new DateTime(2026, 12, 2, 15, 30, 0, DateTimeKind.Utc);

        upgraded.Insert(new LocalLead
        {
            LocalId = Guid.NewGuid(),
            SyncStatus = "PendingUpload",
            NextRetryUtc = expected
        });

        var stored = upgraded.Table<LocalLead>().Single();

        Assert.Equal(expected, stored.NextRetryUtc);
        Assert.False(SyncBackoff.IsDue(stored.NextRetryUtc, expected.AddMinutes(-1)));
    }

    [Fact]
    public void CreateTable_ZweimalHintereinander_IstUnschaedlich()
    {
        using (var old = new SQLiteConnection(_path))
        {
            old.Execute(PreviousSchema);
        }

        using var upgraded = new SQLiteConnection(_path);

        upgraded.CreateTable<LocalLead>();
        upgraded.CreateTable<LocalLead>();

        Assert.Empty(upgraded.Table<LocalLead>().ToList());
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(45, 45)]
    public void Folgetermin_BewahrtStartUndDauerImEntwurf(int? durationMinutes, int expectedMinutes)
    {
        using (var old = new SQLiteConnection(_path))
        {
            old.Execute(PreviousSchema);
        }

        using var upgraded = new SQLiteConnection(_path);
        upgraded.CreateTable<LocalLead>();
        var lead = new LocalLead { FollowUpDate = new DateTime(2026, 12, 14) };
        upgraded.Insert(lead);

        var draft = upgraded.Get<LocalLead>(lead.LocalId);
        Assert.Equal(lead.FollowUpDate, draft.FollowUpDate);
        Assert.Null(draft.FollowUpAppointment);
        Assert.Null(draft.FollowUpAppointmentEnd);

        draft.FollowUpTime = TimeSpan.Zero;
        draft.FollowUpDurationMinutes = durationMinutes;
        upgraded.Update(draft);

        var stored = upgraded.Get<LocalLead>(lead.LocalId);
        var start = new DateTime(2026, 12, 14);
        Assert.Equal(durationMinutes, stored.FollowUpDurationMinutes);
        Assert.Equal(start, stored.FollowUpAppointment);
        Assert.Equal(DateTimeKind.Unspecified, stored.FollowUpAppointment!.Value.Kind);
        Assert.Equal(start.AddMinutes(expectedMinutes), stored.FollowUpAppointmentEnd);
        Assert.Equal(DateTimeKind.Unspecified, stored.FollowUpAppointmentEnd!.Value.Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(60)]
    public void Folgetermin_BerechnetKeinEndeBeiUngueltigerDauer(int durationMinutes)
    {
        var lead = new LocalLead
        {
            FollowUpDate = new DateTime(2026, 12, 14),
            FollowUpTime = new TimeSpan(23, 30, 0),
            FollowUpDurationMinutes = durationMinutes
        };

        Assert.Null(lead.FollowUpAppointmentEnd);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch (IOException)
        {
            // Eine noch gehaltene Datei darf den Testlauf nicht roten.
        }
    }
}
