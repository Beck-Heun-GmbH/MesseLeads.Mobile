using System.Net;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Tests.Fakes;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Anmeldung online, offline und per Biometrie gegen eine Server-Attrappe.
/// Kernregel: Offline geht nur durch, wer vorher online mit genau diesem
/// Passwort angemeldet war - und ein abgelehntes Passwort nie.
/// </summary>
public sealed class AppLoginServiceTests : IDisposable
{
    private const string LoginPath = "api/mobile/auth/login";
    private const string RefreshPath = "api/mobile/auth/refresh";
    private const string UserName = "benutzer";
    private const string Password = "Testpasswort-1";

    private readonly ServiceTestBed _bed = new();

    private void ServerAccepts() =>
        _bed.Server.On(LoginPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}},"displayName":"Benutzer"}"""));

    private void ServerUnreachable()
    {
        _bed.Server.On(LoginPath, _ => throw new HttpRequestException("Kein Netz"));
        _bed.Server.On(RefreshPath, _ => throw new HttpRequestException("Kein Netz"));
    }

    private async Task SignInOnlineOnceAsync()
    {
        ServerAccepts();
        var attempt = await _bed.Login.SignInAsync(UserName, Password);
        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        _bed.Session.EndSession();
    }

    [Fact]
    public async Task Online_LegtSitzungUndOfflineNachweisAn()
    {
        ServerAccepts();

        var attempt = await _bed.Login.SignInAsync(UserName, Password);

        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        Assert.Equal(ServiceTestBed.Token, await _bed.Session.GetTokenAsync());
        Assert.Equal("id:7", await _bed.Session.GetOwnerKeyAsync());
        Assert.False(await _bed.Session.IsOfflineSessionAsync());
        Assert.NotNull(await _bed.OfflineLogins.GetAsync());
    }

    [Fact]
    public async Task FalschesPasswort_WirdAbgelehnt_AuchWennOfflineNachweisExistiert()
    {
        await SignInOnlineOnceAsync();
        _bed.Server.On(LoginPath, () => FakeServer.Json(
            """{"success":false,"error":"Benutzername oder Passwort falsch"}""",
            HttpStatusCode.Unauthorized));

        var attempt = await _bed.Login.SignInAsync(UserName, Password);

        Assert.Equal(LoginOutcome.Rejected, attempt.Outcome);
        Assert.Null(await _bed.Session.GetTokenAsync());
        Assert.False(await _bed.Session.IsOfflineSessionAsync());
    }

    [Fact]
    public async Task OhneNetz_MitBekanntemPasswort_EntsperrtOffline()
    {
        await SignInOnlineOnceAsync();
        ServerUnreachable();

        var attempt = await _bed.Login.SignInAsync(UserName, Password);

        Assert.Equal(LoginOutcome.OfflineUnlocked, attempt.Outcome);
        Assert.True(await _bed.Session.IsOfflineSessionAsync());
        // Offline entsteht kein Sitzungs-Token; der Sync bleibt liegen.
        Assert.Null(await _bed.Session.GetTokenAsync());
    }

    [Fact]
    public async Task OhneNetz_MitFalschemPasswort_BleibtGesperrt()
    {
        await SignInOnlineOnceAsync();
        ServerUnreachable();

        var attempt = await _bed.Login.SignInAsync(UserName, "Anderes-Passwort");

        Assert.Equal(LoginOutcome.Rejected, attempt.Outcome);
        Assert.False(await _bed.Session.IsOfflineSessionAsync());
    }

    [Fact]
    public async Task OhneNetz_OhneFruehereAnmeldung_IstNichtMoeglich()
    {
        ServerUnreachable();

        var attempt = await _bed.Login.SignInAsync(UserName, Password);

        Assert.Equal(LoginOutcome.OfflineUnavailable, attempt.Outcome);
    }

    [Fact]
    public async Task Offline_SyncSendetNichts()
    {
        await SignInOnlineOnceAsync();
        ServerUnreachable();
        await _bed.Login.SignInAsync(UserName, Password);

        var result = await _bed.Sync.SyncPendingAsync();

        Assert.False(result.Success);
        Assert.Equal(0, _bed.Server.Count("api/mobile/sync/lead"));
    }

    [Fact]
    public async Task Biometrie_OhneGeraeteToken_IstNichtEingerichtet()
    {
        await SignInOnlineOnceAsync();

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.NotConfigured, attempt.Outcome);
    }

    [Fact]
    public async Task Biometrie_MitGueltigemGeraeteToken_MeldetAn()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Server.On(RefreshPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}}}"""));

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        Assert.Equal(ServiceTestBed.Token, await _bed.Session.GetTokenAsync());
    }

    [Fact]
    public async Task Biometrie_WiderrufenesToken_LoeschtGeraeteTokenUndOfflineNachweis()
    {
        await SignInOnlineOnceAsync();
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Server.On(RefreshPath, FakeServer.SessionRejected);

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.Rejected, attempt.Outcome);
        Assert.Null(await _bed.DeviceTokens.GetTokenAsync());
        Assert.Null(await _bed.OfflineLogins.GetAsync());
    }

    [Fact]
    public async Task Biometrie_Abgebrochen_MeldetNichtAn()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Biometrics.Succeeds = false;

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.BiometricFailed, attempt.Outcome);
        Assert.Empty(_bed.Server.Requests);
    }

    public void Dispose() => _bed.Dispose();
}
