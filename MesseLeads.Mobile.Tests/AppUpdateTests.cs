using System.Net;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Tests.Fakes;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Updateprüfung: Vergleich der Buildnummern, Zwischenspeicher für den
/// Offline-Fall und die Upload-Sperre unter dem Mindest-Build.
/// </summary>
public sealed class AppUpdateTests : IDisposable
{
    private const string VersionPath = "api/mobile/app/version";
    private const string LeadPath = "api/mobile/sync/lead";

    private readonly ServiceTestBed _bed = new();

    [Theory]
    [InlineData(5, 5, null, AppUpdateState.UpToDate)]
    [InlineData(6, 5, null, AppUpdateState.UpToDate)] // Testbuild ueber dem freigegebenen
    [InlineData(4, 5, null, AppUpdateState.Available)]
    [InlineData(4, 5, 4, AppUpdateState.Available)]
    [InlineData(3, 5, 4, AppUpdateState.Required)]
    public void Evaluate_VergleichtBuildnummern(int current, int latest, int? minimum, AppUpdateState expected)
    {
        var info = new AppVersionInfo { LatestVersion = "1.3", LatestBuild = latest, MinimumBuild = minimum };

        Assert.Equal(expected, AppUpdateCheck.Evaluate(current, info));
    }

    [Fact]
    public void Evaluate_OhneGepflegteVersion_IstUnbekannt()
    {
        Assert.Equal(AppUpdateState.Unknown, AppUpdateCheck.Evaluate(5, null));
        Assert.Equal(AppUpdateState.Unknown, AppUpdateCheck.Evaluate(5, new AppVersionInfo()));
        Assert.Equal(AppUpdateState.Unknown, AppUpdateCheck.Evaluate(null, new AppVersionInfo { LatestBuild = 5 }));
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData(" 12 ", 12)]
    [InlineData("1.3", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParseBuild_NurGanzeZahlen(string? raw, int? expected)
    {
        Assert.Equal(expected, AppUpdateCheck.ParseBuild(raw));
    }

    [Fact]
    public async Task Check_MeldetNeuereVersion_UndMerktSieSich()
    {
        _bed.Server.On(VersionPath, () => FakeServer.Json("""{"latestVersion":"1.4","latestBuild":11}"""));
        var changed = 0;
        _bed.Updates.Changed += (_, _) => changed++;

        await _bed.Updates.CheckAsync(force: true);

        Assert.Equal(AppUpdateState.Available, _bed.Updates.State);
        Assert.Equal(1, changed);
        Assert.Contains("1.4", _bed.Updates.BannerText);

        // Ein neuer Start ohne Netz kennt das Ergebnis noch.
        var restarted = new AppUpdateService(new HttpClient(new FakeServer()) { BaseAddress = new Uri("https://server.test/") },
            _bed.Preferences, _bed.Environment);
        Assert.Equal(AppUpdateState.Available, restarted.State);
    }

    [Fact]
    public async Task Check_ServerOhneEndpunkt_BehaeltLetztenStand()
    {
        _bed.Server.On(VersionPath, () => FakeServer.Json("""{"latestVersion":"1.4","latestBuild":11}"""));
        await _bed.Updates.CheckAsync(force: true);

        _bed.Server.On(VersionPath, () => new HttpResponseMessage(HttpStatusCode.NotFound));
        await _bed.Updates.CheckAsync(force: true);

        Assert.Equal(AppUpdateState.Available, _bed.Updates.State);
    }

    [Fact]
    public async Task Check_HaeltMindestabstandEin()
    {
        _bed.Server.On(VersionPath, () => FakeServer.Json("{}"));

        await _bed.Updates.CheckAsync(force: true);
        await _bed.Updates.CheckAsync();

        Assert.Equal(1, _bed.Server.Count(VersionPath));
    }

    [Fact]
    public async Task UnterMindestBuild_LaedtNichtsHoch_LeadBleibtOffen()
    {
        await _bed.SignInAsync();
        var lead = await _bed.AddPendingLeadAsync();
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"success":true,"serverId":42}"""));
        _bed.Server.On(VersionPath, () => FakeServer.Json("""{"latestVersion":"1.4","latestBuild":12,"minimumBuild":11}"""));
        await _bed.Updates.CheckAsync(force: true);

        var result = await _bed.Sync.SyncPendingAsync();

        var stored = await _bed.ReloadAsync(lead);
        Assert.False(result.Success);
        Assert.Equal(0, _bed.Server.Count(LeadPath));
        Assert.Equal("PendingUpload", stored.SyncStatus);
        Assert.Equal(0, stored.SyncRetryCount);
        Assert.Empty(await _bed.History.GetRecentAsync());
    }

    [Fact]
    public async Task NachUpdate_LaedtWiederHoch()
    {
        await _bed.SignInAsync();
        await _bed.AddPendingLeadAsync();
        _bed.Server.On(LeadPath, () => FakeServer.Json("""{"success":true,"serverId":42}"""));
        _bed.Server.On(VersionPath, () => FakeServer.Json("""{"latestBuild":12,"minimumBuild":11}"""));
        await _bed.Updates.CheckAsync(force: true);

        // Verwaltung nimmt den Mindest-Build zurueck.
        _bed.Server.On(VersionPath, () => FakeServer.Json("""{"latestBuild":12}"""));
        await _bed.Updates.CheckAsync(force: true);

        var result = await _bed.Sync.SyncPendingAsync();

        Assert.True(result.Success);
        Assert.Equal(1, result.Synced);
    }

    public void Dispose() => _bed.Dispose();
}
