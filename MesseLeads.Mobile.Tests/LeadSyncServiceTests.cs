using System.Net;
using MesseLeads.Mobile.Tests.Fakes;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Der Synchronisationslauf gegen eine Server-Attrappe und eine echte
/// SQLite-Datenbank. Im Mittelpunkt steht, dass kein Lead verloren geht oder
/// zu Unrecht als fehlerhaft gilt.
/// </summary>
public sealed class LeadSyncServiceTests : IDisposable
{
    private const string LeadPath = "api/mobile/sync/lead";

    private readonly ServiceTestBed _bed = new();

    [Fact]
    public async Task Erfolg_MarkiertLeadAlsUebertragen()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"success":true,"serverId":42}"""));

        var result = await _bed.Sync.SyncPendingAsync();

        var stored = await _bed.ReloadAsync(lead);
        Assert.True(result.Success);
        Assert.Equal(1, result.Synced);
        Assert.Equal("Synced", stored.SyncStatus);
        Assert.Equal(42, stored.ServerId);
    }

    [Fact]
    public async Task OhneNetz_SendetNichts_LeadBleibtUnberuehrt()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        _bed.Network.HasInternet = false;

        var result = await _bed.Sync.SyncPendingAsync();

        var stored = await _bed.ReloadAsync(lead);
        Assert.False(result.Success);
        Assert.Empty(_bed.Server.Requests);
        Assert.Equal("PendingUpload", stored.SyncStatus);
        Assert.Equal(0, stored.SyncRetryCount);
    }

    [Fact]
    public async Task OhneAnmeldung_SendetNichts()
    {
        var result = await _bed.Sync.SyncPendingAsync();

        Assert.False(result.Success);
        Assert.Empty(_bed.Server.Requests);
    }

    [Fact]
    public async Task AbgelaufeneSitzung_BrichtAb_OhneLeadsAlsFehlerhaftZuMarkieren()
    {
        await _bed.SignInAsync();
        var first = await _bed.AddPendingLeadAsync("Erster");
        var second = await _bed.AddPendingLeadAsync("Zweiter");
        _bed.Server.On(LeadPath, FakeServer.SessionRejected);

        var result = await _bed.Sync.SyncPendingAsync();

        Assert.False(result.Success);
        // Nach der ersten Ablehnung geht kein weiterer Lead mehr raus.
        Assert.Equal(1, _bed.Server.Count(LeadPath));

        foreach (var lead in new[] { first, second })
        {
            var stored = await _bed.ReloadAsync(lead);
            Assert.Equal("PendingUpload", stored.SyncStatus);
            Assert.Equal(0, stored.SyncRetryCount);
            Assert.Null(stored.LastSyncError);
        }
    }

    [Fact]
    public async Task VerbindungBrichtAb_LeadBleibtOffen_OhneFehlervermerk()
    {
        await _bed.SignInAsync();
        var first = await _bed.AddPendingLeadAsync("Erster");
        var second = await _bed.AddPendingLeadAsync("Zweiter");
        _bed.Server.On(LeadPath, _ => throw new HttpRequestException("Verbindung getrennt"));

        var result = await _bed.Sync.SyncPendingAsync();

        Assert.False(result.Success);
        Assert.Equal(1, _bed.Server.Count(LeadPath));

        foreach (var lead in new[] { first, second })
        {
            var stored = await _bed.ReloadAsync(lead);
            Assert.Equal("PendingUpload", stored.SyncStatus);
            Assert.Equal(0, stored.SyncRetryCount);
        }
    }

    [Fact]
    public async Task Serverfehler_VermerktFehler_UndWartezeit()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"title":"Kaputt"}""", HttpStatusCode.InternalServerError));

        var result = await _bed.Sync.SyncPendingAsync();

        var stored = await _bed.ReloadAsync(lead);
        Assert.Equal(1, result.Failed);
        Assert.Equal("PendingUpload", stored.SyncStatus);
        Assert.Equal(1, stored.SyncRetryCount);
        Assert.NotNull(stored.LastSyncError);
        Assert.NotNull(stored.NextRetryUtc);
    }

    [Fact]
    public async Task AutomatischerLauf_UeberspringtLeadsInDerWartezeit_ManuellerNicht()
    {
        await _bed.SignInAsync();
        await _bed.AddPendingLeadAsync();
        _bed.Server.On(LeadPath, () => FakeServer.Json("{}", HttpStatusCode.InternalServerError));
        await _bed.Sync.SyncPendingAsync();
        Assert.Equal(1, _bed.Server.Count(LeadPath));

        await _bed.Sync.SyncPendingAsync(MesseLeads.Mobile.Models.LeadSyncTrigger.Network, automatic: true);
        Assert.Equal(1, _bed.Server.Count(LeadPath));

        await _bed.Sync.SyncPendingAsync();
        Assert.Equal(2, _bed.Server.Count(LeadPath));
    }

    [Fact]
    public async Task FehlendePflichtangabe_GehtNichtRaus()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        lead.Phone = null;
        await _bed.Leads.SaveAsync(lead);
        _bed.Server.On("api/mobile/config/required-lead-fields", () => FakeServer.Json("""["Phone"]"""));
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"success":true,"serverId":42}"""));

        var result = await _bed.Sync.SyncPendingAsync();

        var stored = await _bed.ReloadAsync(lead);
        Assert.Equal(0, _bed.Server.Count(LeadPath));
        Assert.Equal(1, result.Failed);
        Assert.Equal("PendingUpload", stored.SyncStatus);
    }

    [Fact]
    public async Task SpeichernWaehrendDesUploads_AenderungBleibt_UndGehtBeimNaechstenLaufRaus()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();

        _bed.Server.On(LeadPath, async _ =>
        {
            // Der Benutzer bearbeitet den Lead, waehrend der Upload unterwegs ist.
            var editing = await _bed.ReloadAsync(lead);
            await Task.Delay(5);
            editing.Company = "Geaenderte GmbH";
            await _bed.Leads.SaveAsync(editing);

            return FakeServer.Json("""{"success":true,"serverId":42}""");
        });

        await _bed.Sync.SyncPendingAsync();

        var stored = await _bed.ReloadAsync(lead);
        Assert.Equal("Geaenderte GmbH", stored.Company);
        Assert.Equal(42, stored.ServerId);
        Assert.Equal("PendingUpdate", stored.SyncStatus);

        // Der naechste Lauf liefert die Aenderung nach.
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"success":true,"serverId":42}"""));
        await _bed.Sync.SyncPendingAsync();

        Assert.Equal("Synced", (await _bed.ReloadAsync(lead)).SyncStatus);
    }

    [Fact]
    public async Task SpeichernNachDemUpload_SetztUebertragenenLeadNichtZurueck()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"success":true,"serverId":42}"""));

        // Der Wizard haelt noch das Objekt von vor dem Lauf.
        var heldByWizard = await _bed.ReloadAsync(lead);
        await _bed.Sync.SyncPendingAsync();
        await _bed.Leads.SaveAsync(heldByWizard);

        var stored = await _bed.ReloadAsync(lead);
        Assert.Equal(42, stored.ServerId);
        Assert.Equal("PendingUpdate", stored.SyncStatus);
    }

    [Fact]
    public async Task ZweiLaeufeGleichzeitig_SendenJedenLeadNurEinmal()
    {
        await _bed.SignInAsync();
        await _bed.AddPendingLeadAsync();
        var release = new TaskCompletionSource();
        _bed.Server.On(LeadPath, async _ =>
        {
            await release.Task;
            return FakeServer.Json("""{"success":true,"serverId":42}""");
        });

        var first = _bed.Sync.SyncPendingAsync();
        var second = _bed.Sync.SyncPendingAsync();
        release.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(1, _bed.Server.Count(LeadPath));
    }

    [Fact]
    public async Task Abbruch_DurchDenBenutzer_LaesstLeadOffen()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        using var cancel = new CancellationTokenSource();
        _bed.Server.On(LeadPath, _ =>
        {
            cancel.Cancel();
            throw new OperationCanceledException(cancel.Token);
        });

        var result = await _bed.Sync.SyncPendingAsync(cancel.Token);

        var stored = await _bed.ReloadAsync(lead);
        Assert.False(result.Success);
        Assert.Equal("PendingUpload", stored.SyncStatus);
        Assert.Equal(0, stored.SyncRetryCount);
    }

    public void Dispose() => _bed.Dispose();
}
