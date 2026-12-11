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

    // ---- Geraete-Token hinter der Biometrie ----

    [Fact]
    public async Task GeraeteToken_LiegtGeschuetzt_NichtImSchluesselbund()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);

        Assert.Equal("geraete-token", _bed.Vault.Secret);
        Assert.Null(await _bed.SecureStore.GetAsync("device_login_token"));
        Assert.True(await _bed.DeviceTokens.HasTokenAsync());
    }

    [Fact]
    public async Task GeschuetztesToken_NachNeustart_NurMitBiometrieLesbar()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);

        // Ein frischer Speicher wie nach einem Neustart der App.
        var restarted = new DeviceTokenStore(_bed.SecureStore, _bed.Vault);

        Assert.True(await restarted.HasTokenAsync());
        Assert.Null(await restarted.GetTokenAsync());
        Assert.Equal(0, _bed.Vault.Prompts);
    }

    [Fact]
    public async Task GeschuetztesToken_Abgebrochen_SendetNichts_UndBehaeltToken()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Biometrics.Succeeds = false;

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.BiometricFailed, attempt.Outcome);
        Assert.Empty(_bed.Server.Requests);
        Assert.True(await _bed.DeviceTokens.HasTokenAsync());
    }

    [Fact]
    public async Task GeaenderteBiometrie_MachtTokenUngueltig_UndVerlangtPasswort()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Vault.Invalidated = true;

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.NotConfigured, attempt.Outcome);
        Assert.Empty(_bed.Server.Requests);
        Assert.False(await _bed.DeviceTokens.HasTokenAsync());
        Assert.False(await _bed.Login.IsBiometricSignInReadyAsync());
    }

    [Fact]
    public async Task AltesUngeschuetztesToken_WandertNachErfolgreicherBiometrieInDenGeschuetztenSpeicher()
    {
        // So hat eine fruehere App-Version das Token abgelegt.
        await _bed.SecureStore.SetAsync("device_login_token", "altes-token");
        await _bed.SecureStore.SetAsync("device_login_user", UserName);
        _bed.Server.On(RefreshPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}}}"""));

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        Assert.Equal("altes-token", _bed.Vault.Secret);
        Assert.Null(await _bed.SecureStore.GetAsync("device_login_token"));
        Assert.Equal(0, _bed.Vault.Prompts);
    }

    [Fact]
    public async Task OhneGeschuetztenSpeicher_BleibtEsBeimSchluesselbund()
    {
        _bed.Vault.IsSupported = false;
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Server.On(RefreshPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}}}"""));

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        Assert.Equal("geraete-token", await _bed.SecureStore.GetAsync("device_login_token"));
        Assert.Null(_bed.Vault.Secret);
    }

    [Fact]
    public async Task AbgelaufenesGeschuetztesToken_FragtGarNichtErst()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddMinutes(-1), UserName);

        var attempt = await _bed.Login.SignInWithBiometricsAsync();

        Assert.Equal(LoginOutcome.NotConfigured, attempt.Outcome);
        Assert.Equal(0, _bed.Vault.Prompts);
    }

    [Fact]
    public async Task OfflinePerBiometrie_HoltSitzungSpaeterOhneZweiteAbfrageZurueck()
    {
        await SignInOnlineOnceAsync();
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);
        _bed.Session.EndSession();

        // Nach einem Neustart: Das Token liegt nur noch geschuetzt vor.
        var restarted = new DeviceTokenStore(_bed.SecureStore, _bed.Vault);
        var login = new AppLoginService(_bed.AuthClient, _bed.Session, _bed.OfflineLogins, restarted, _bed.Biometrics, _bed.SharedDevice);
        ServerUnreachable();

        var offline = await login.SignInWithBiometricsAsync();
        Assert.Equal(LoginOutcome.OfflineUnlocked, offline.Outcome);
        Assert.Equal(1, _bed.Vault.Prompts);

        // Das Netz ist wieder da.
        _bed.Server.On(RefreshPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}}}"""));

        Assert.True(await login.TryRestoreServerSessionAsync());
        Assert.Equal(1, _bed.Vault.Prompts);
        Assert.Equal(ServiceTestBed.Token, await _bed.Session.GetTokenAsync());
    }

    [Fact]
    public async Task Abmelden_LoeschtAuchDenGeschuetztenEintrag()
    {
        await _bed.DeviceTokens.SaveAsync("geraete-token", DateTime.UtcNow.AddDays(30), UserName);

        _bed.Login.ForgetPasswordlessSignIn();

        Assert.Null(_bed.Vault.Secret);
        Assert.False(await _bed.DeviceTokens.HasTokenAsync());
    }

    public void Dispose() => _bed.Dispose();
}
