using System.Text.Json;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Tests.Fakes;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Modus "Geteiltes Geraet" fuer die Standgeraete: PIN je Benutzer und
/// Geraet, Benutzerauswahl, kein Face ID, 15 Minuten, und die Leads aller
/// Benutzer gehen hoch - jeder in seinem eigenen Namen.
/// </summary>
public sealed class SharedDeviceTests : IDisposable
{
    private const string LoginPath = "api/mobile/auth/login";
    private const string RefreshPath = "api/mobile/auth/refresh";
    private const string DeviceTokenPath = "api/mobile/auth/device-token";
    private const string LogoutPath = "api/mobile/auth/logout";
    private const string LeadPath = "api/mobile/sync/lead";
    private const string UserName = "benutzer";
    private const string Password = "Testpasswort-1";
    private const string Pin = "2580";

    private readonly ServiceTestBed _bed = new();

    public SharedDeviceTests()
    {
        _bed.Server.On(DeviceTokenPath, () => FakeServer.Json(
            """{"success":true,"deviceToken":"geraet-7","expiresUtc":"2099-01-01T00:00:00Z"}"""));
        _bed.Server.On(LogoutPath, () => FakeServer.Json("{}"));
    }

    private Task EnableAsync() => _bed.SecureStore.SetAsync(AuthSessionService.SharedDeviceModeKey, "true");

    private void ServerAccepts(bool isAdmin = false) =>
        _bed.Server.On(LoginPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}},"displayName":"Benutzer","isAdmin":{{(isAdmin ? "true" : "false")}}}"""));

    private void RefreshAccepts() =>
        _bed.Server.On(RefreshPath, () => FakeServer.Json(
            $$"""{"success":true,"token":"{{ServiceTestBed.Token}}","userId":{{ServiceTestBed.UserId}},"displayName":"Benutzer"}"""));

    private void ServerUnreachable()
    {
        _bed.Server.On(LoginPath, _ => throw new HttpRequestException("Kein Netz"));
        _bed.Server.On(RefreshPath, _ => throw new HttpRequestException("Kein Netz"));
    }

    /// <summary>Anmeldung mit Passwort, PIN vergeben, wieder abmelden.</summary>
    private async Task SetUpUserWithPinAsync()
    {
        await EnableAsync();
        ServerAccepts();
        Assert.Equal(LoginOutcome.Success, (await _bed.Login.SignInAsync(UserName, Password)).Outcome);
        Assert.Equal(DevicePinProblem.None, await _bed.Login.SetDevicePinAsync(Pin));
        await _bed.Login.SignOutAsync(keepPasswordlessSignIn: true);
    }

    private async Task ChangeAccountAsync(int userId, Action<DeviceAccount> change)
    {
        var accounts = JsonSerializer.Deserialize<List<DeviceAccount>>(
            (await _bed.SecureStore.GetAsync("shared_device_accounts"))!)!;
        change(accounts.Single(x => x.UserId == userId));
        await _bed.SecureStore.SetAsync("shared_device_accounts", JsonSerializer.Serialize(accounts));
    }

    // ---- PIN-Regeln ----

    [Theory]
    [InlineData("2580")]
    [InlineData("7391")]
    [InlineData("20480")]
    [InlineData("13572468")]
    public void Pin_Erlaubt(string pin) => Assert.Equal(DevicePinProblem.None, DevicePin.Check(pin));

    [Theory]
    [InlineData("123", DevicePinProblem.Length)]
    [InlineData("123456789", DevicePinProblem.Length)]
    [InlineData("", DevicePinProblem.Length)]
    [InlineData("12a4", DevicePinProblem.NotDigits)]
    [InlineData("0000", DevicePinProblem.TooSimple)]
    [InlineData("1234", DevicePinProblem.TooSimple)]
    [InlineData("0123", DevicePinProblem.TooSimple)]
    [InlineData("4321", DevicePinProblem.TooSimple)]
    [InlineData("98765", DevicePinProblem.TooSimple)]
    [InlineData("1212", DevicePinProblem.TooSimple)]
    [InlineData("123123", DevicePinProblem.TooSimple)]
    [InlineData("11111111", DevicePinProblem.TooSimple)]
    public void Pin_Abgelehnt(string pin, DevicePinProblem expected) => Assert.Equal(expected, DevicePin.Check(pin));

    [Fact]
    public void Pin_LiegtNurAlsAbdruckVor()
    {
        var (salt, hash) = DevicePin.CreateHash(Pin);

        Assert.DoesNotContain(Pin, hash);
        Assert.True(DevicePin.Matches(Pin, salt, hash));
        Assert.False(DevicePin.Matches("2581", salt, hash));
    }

    // ---- Anmeldung ----

    [Fact]
    public async Task PasswortLogin_LegtBenutzerAn_HoltGeraeteToken_UndVerlangtPin()
    {
        await EnableAsync();
        ServerAccepts();

        await _bed.Login.SignInAsync(UserName, Password);

        var account = await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId);
        Assert.NotNull(account);
        Assert.Equal("Benutzer", account.DisplayName);
        Assert.Equal("geraet-7", account.DeviceToken);
        Assert.True(await _bed.Login.NeedsDevicePinAsync());

        Assert.Equal(DevicePinProblem.TooSimple, await _bed.Login.SetDevicePinAsync("1234"));
        Assert.True(await _bed.Login.NeedsDevicePinAsync());

        Assert.Equal(DevicePinProblem.None, await _bed.Login.SetDevicePinAsync(Pin));
        Assert.False(await _bed.Login.NeedsDevicePinAsync());
    }

    [Fact]
    public async Task OhneModus_KeinKonto_KeinePin()
    {
        ServerAccepts();

        await _bed.Login.SignInAsync(UserName, Password);

        Assert.Null(await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId));
        Assert.False(await _bed.Login.NeedsDevicePinAsync());
        Assert.Equal(0, _bed.Server.Count(DeviceTokenPath));
    }

    [Fact]
    public async Task PinLogin_Online_HoltSitzungMitGeraeteToken()
    {
        await SetUpUserWithPinAsync();
        RefreshAccepts();

        var accounts = await _bed.SharedDevice.GetPinAccountsAsync();
        var attempt = await _bed.Login.SignInWithPinAsync(accounts.Single().UserId, Pin);

        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        Assert.Equal(ServiceTestBed.Token, await _bed.Session.GetTokenAsync());
        Assert.Equal("id:7", await _bed.Session.GetOwnerKeyAsync());
    }

    [Fact]
    public async Task PinLogin_Offline_EntsperrtOhneSitzung()
    {
        await SetUpUserWithPinAsync();
        ServerUnreachable();

        var attempt = await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, Pin);

        Assert.Equal(LoginOutcome.OfflineUnlocked, attempt.Outcome);
        Assert.True(await _bed.Session.IsUnlockedAsync());
        Assert.Null(await _bed.Session.GetTokenAsync());
    }

    [Fact]
    public async Task FuenfFalschePins_SperrenDiePin_PasswortHebtSperreAuf()
    {
        await SetUpUserWithPinAsync();
        RefreshAccepts();

        for (var i = 1; i < DevicePin.MaximumAttempts; i++)
        {
            var wrong = await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, "9137");
            Assert.Equal(LoginOutcome.Rejected, wrong.Outcome);
        }

        await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, "9137");

        // Gesperrt: Auch die richtige PIN hilft nicht mehr, und der Benutzer
        // steht nicht mehr in der Auswahl.
        var locked = await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, Pin);
        Assert.Equal(LoginOutcome.Rejected, locked.Outcome);
        Assert.Null(await _bed.Session.GetTokenAsync());
        Assert.Empty(await _bed.SharedDevice.GetPinAccountsAsync());

        ServerAccepts();
        await _bed.Login.SignInAsync(UserName, Password);
        Assert.True(await _bed.Login.NeedsDevicePinAsync());
    }

    [Fact]
    public async Task RichtigePin_SetztFehlversucheZurueck()
    {
        await SetUpUserWithPinAsync();
        RefreshAccepts();

        for (var i = 0; i < DevicePin.MaximumAttempts - 1; i++)
        {
            await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, "9137");
        }

        Assert.Equal(LoginOutcome.Success, (await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, Pin)).Outcome);
        Assert.Equal(0, (await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId))!.FailedPinAttempts);
    }

    [Fact]
    public async Task PinNachSiebenTagen_Abgelaufen()
    {
        await SetUpUserWithPinAsync();
        await ChangeAccountAsync(ServiceTestBed.UserId, x => x.LastPasswordLoginUtc = DateTime.UtcNow.AddDays(-8));
        RefreshAccepts();

        var attempt = await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, Pin);

        Assert.Equal(LoginOutcome.OfflineExpired, attempt.Outcome);
        Assert.Empty(await _bed.SharedDevice.GetPinAccountsAsync());
        Assert.Equal(0, _bed.Server.Count(RefreshPath));
    }

    [Fact]
    public async Task VomServerAufgehobenesToken_LoeschtPin()
    {
        await SetUpUserWithPinAsync();
        _bed.Server.On(RefreshPath, () => FakeServer.Json("""{"success":false,"error":"Widerrufen"}""", System.Net.HttpStatusCode.Unauthorized));

        var attempt = await _bed.Login.SignInWithPinAsync(ServiceTestBed.UserId, Pin);

        Assert.Equal(LoginOutcome.Rejected, attempt.Outcome);
        Assert.Empty(await _bed.SharedDevice.GetPinAccountsAsync());
        Assert.Null((await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId))!.DeviceToken);
    }

    [Fact]
    public async Task Biometrie_IstImModusAus()
    {
        await _bed.DeviceTokens.SaveAsync("altes-token", DateTime.UtcNow.AddDays(30), UserName);
        Assert.True(await _bed.Login.IsBiometricSignInReadyAsync());

        await EnableAsync();

        Assert.False(await _bed.Login.IsBiometricSignInReadyAsync());
        Assert.Equal(LoginOutcome.BiometricUnavailable, (await _bed.Login.SignInWithBiometricsAsync()).Outcome);
    }

    [Fact]
    public async Task NachFuenfzehnMinutenOhneBedienung_Abgemeldet()
    {
        await EnableAsync();
        await _bed.SignInAsync();
        Assert.True(await _bed.Session.HasValidSessionAsync());

        await _bed.SecureStore.SetAsync("last_activity_utc", DateTime.UtcNow.AddMinutes(-16).ToString("O"));

        Assert.False(await _bed.Session.HasValidSessionAsync());
    }

    // ---- Umschalten ----

    [Fact]
    public async Task Umschalten_NurAdmin()
    {
        ServerAccepts(isAdmin: false);
        await _bed.Login.SignInAsync(UserName, Password);

        var attempt = await _bed.Login.SetSharedDeviceModeAsync(true);

        Assert.Equal(LoginOutcome.Rejected, attempt.Outcome);
        Assert.False(await _bed.SharedDevice.IsEnabledAsync());
    }

    [Fact]
    public async Task Umschalten_NichtNachOfflineEntsperrung()
    {
        ServerAccepts(isAdmin: true);
        await _bed.Login.SignInAsync(UserName, Password);
        _bed.Session.EndSession();
        ServerUnreachable();
        Assert.Equal(LoginOutcome.OfflineUnlocked, (await _bed.Login.SignInAsync(UserName, Password)).Outcome);

        var attempt = await _bed.Login.SetSharedDeviceModeAsync(true);

        Assert.Equal(LoginOutcome.NotConfigured, attempt.Outcome);
        Assert.False(await _bed.SharedDevice.IsEnabledAsync());
    }

    [Fact]
    public async Task Einschalten_DurchAdmin_RaeumtFaceIdAb_UndMachtIhnZumErstenBenutzer()
    {
        ServerAccepts(isAdmin: true);
        await _bed.Login.SignInAsync(UserName, Password);
        await _bed.DeviceTokens.SaveAsync("biometrie-token", DateTime.UtcNow.AddDays(30), UserName);

        var attempt = await _bed.Login.SetSharedDeviceModeAsync(true);

        Assert.Equal(LoginOutcome.Success, attempt.Outcome);
        Assert.True(await _bed.SharedDevice.IsEnabledAsync());
        Assert.False(await _bed.DeviceTokens.HasTokenAsync());

        var account = await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId);
        Assert.Equal(UserName, account!.UserName);
        Assert.Equal("geraet-7", account.DeviceToken);
        Assert.True(await _bed.Login.NeedsDevicePinAsync());
    }

    [Fact]
    public async Task Ausschalten_LoeschtAllePins()
    {
        await SetUpUserWithPinAsync();
        ServerAccepts(isAdmin: true);
        await _bed.Login.SignInAsync(UserName, Password);

        await _bed.Login.SetSharedDeviceModeAsync(false);

        Assert.False(await _bed.SharedDevice.IsEnabledAsync());
        Assert.Empty(await _bed.SharedDevice.GetPinAccountsAsync());

        await _bed.SharedDevice.PruneAsync(new HashSet<string>());
        Assert.Empty(await _bed.SharedDevice.GetAccountsAsync());
    }

    [Fact]
    public async Task Entfernen_MitOffenenLeads_BehaeltTokenBisZumUpload()
    {
        await SetUpUserWithPinAsync();

        await _bed.SharedDevice.RemoveUserAsync(ServiceTestBed.UserId, hasPendingLeads: true);

        Assert.Empty(await _bed.SharedDevice.GetPinAccountsAsync());
        var account = await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId);
        Assert.Equal("geraet-7", account!.DeviceToken);

        await _bed.SharedDevice.PruneAsync(new HashSet<string> { "id:7" });
        Assert.NotNull(await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId));

        await _bed.SharedDevice.PruneAsync(new HashSet<string>());
        Assert.Null(await _bed.SharedDevice.GetAsync(ServiceTestBed.UserId));
    }

    [Fact]
    public async Task NeuerBenutzerOhnePin_WirdNichtWeggeraeumt()
    {
        await EnableAsync();
        ServerAccepts();
        await _bed.Login.SignInAsync(UserName, Password);

        await _bed.SharedDevice.PruneAsync(new HashSet<string>());

        Assert.True(await _bed.Login.NeedsDevicePinAsync());
    }

    // ---- Leads der Kollegen ----

    /// <summary>Ein Kollege mit Geraete-Token und einem offenen Lead.</summary>
    private async Task<LocalLead> AddColleagueLeadAsync(int userId)
    {
        await _bed.SharedDevice.RecordPasswordLoginAsync(userId, "kollege" + userId, "Kollege " + userId, false);
        await _bed.SharedDevice.SaveDeviceTokenAsync(userId, "geraet-" + userId, null);

        await _bed.Session.SaveLoginAsync(
            new MobileLoginResponse { Success = true, Token = "sitzung-" + userId, UserId = userId },
            "kollege" + userId);
        var lead = await _bed.AddPendingLeadAsync("Kollege");
        _bed.Session.EndSession();
        return lead;
    }

    /// <summary>Server, der jeden Lead mit dem Token beantwortet, unter dem er kam.</summary>
    private List<string> RecordUploadTokens()
    {
        var tokens = new List<string>();
        var serverId = 100;

        _bed.Server.On(RefreshPath, async request =>
        {
            var body = await request.Content!.ReadAsStringAsync();
            var userId = body.Contains("geraet-8") ? 8 : 7;
            return FakeServer.Json(
                $$"""{"success":true,"token":"sitzung-{{userId}}","userId":{{userId}}}""");
        });
        _bed.Server.On(LeadPath, request =>
        {
            lock (tokens)
            {
                tokens.Add(request.Headers.Authorization!.Parameter!);
                serverId++;
                return Task.FromResult(FakeServer.Json($$"""{"success":true,"serverId":{{serverId}}}"""));
            }
        });

        return tokens;
    }

    [Fact]
    public async Task LeadsDerKollegen_GehenMitDerenTokenHoch_EigeneBleibenDemEigenenLauf()
    {
        await EnableAsync();
        var colleagueLead = await AddColleagueLeadAsync(8);
        await _bed.SignInAsync();
        var ownLead = await _bed.AddPendingLeadAsync();
        var tokens = RecordUploadTokens();

        var uploaded = await _bed.SharedUploads.UploadOtherUsersAsync();

        Assert.Equal(1, uploaded);
        Assert.Equal(["sitzung-8"], tokens);
        Assert.Equal("Synced", (await _bed.Leads.GetAllForOwnerAsync("id:8")).Single().SyncStatus);
        Assert.Equal("PendingUpload", (await _bed.ReloadAsync(ownLead)).SyncStatus);
        Assert.Equal(1, _bed.Server.Count(LogoutPath));
        Assert.Equal(colleagueLead.LocalId, (await _bed.Leads.GetAllForOwnerAsync("id:8")).Single().LocalId);
    }

    [Fact]
    public async Task OhneAnmeldung_GehenAlleHoch_DieEinToken_Haben()
    {
        await EnableAsync();
        await AddColleagueLeadAsync(8);
        await AddColleagueLeadAsync(7);
        var tokens = RecordUploadTokens();

        var uploaded = await _bed.SharedUploads.UploadOtherUsersAsync();

        Assert.Equal(2, uploaded);
        Assert.Equal(["sitzung-7", "sitzung-8"], tokens.Order());
    }

    [Fact]
    public async Task AngemeldetSiehtNurEigeneLeads()
    {
        await EnableAsync();
        await AddColleagueLeadAsync(8);
        await _bed.SignInAsync();
        await _bed.AddPendingLeadAsync();

        Assert.Single(await _bed.Leads.GetAllAsync());
        Assert.Single(await _bed.Leads.GetPendingSyncAsync());
    }

    [Fact]
    public async Task AbgelehntesTokenEinesKollegen_LeadBleibt_TokenWeg()
    {
        await EnableAsync();
        await AddColleagueLeadAsync(8);
        _bed.Server.On(RefreshPath, () => FakeServer.Json("""{"success":false}""", System.Net.HttpStatusCode.Unauthorized));

        var uploaded = await _bed.SharedUploads.UploadOtherUsersAsync();

        Assert.Equal(0, uploaded);
        Assert.Equal("PendingUpload", (await _bed.Leads.GetAllForOwnerAsync("id:8")).Single().SyncStatus);
        Assert.Null((await _bed.SharedDevice.GetAsync(8))!.DeviceToken);
        Assert.Equal(0, _bed.Server.Count(LeadPath));
    }

    [Fact]
    public async Task OhneNetz_KeinVersuch()
    {
        await EnableAsync();
        await AddColleagueLeadAsync(8);
        _bed.Network.HasInternet = false;

        Assert.Equal(0, await _bed.SharedUploads.UploadOtherUsersAsync());
        Assert.Equal(0, _bed.Server.Count(RefreshPath));
    }

    [Fact]
    public async Task EntfernterKollege_WirdNachDemUploadWeggeraeumt()
    {
        await EnableAsync();
        await AddColleagueLeadAsync(8);
        await _bed.SharedDevice.RemoveUserAsync(8, hasPendingLeads: true);
        RecordUploadTokens();

        await _bed.SharedUploads.UploadOtherUsersAsync();

        Assert.Null(await _bed.SharedDevice.GetAsync(8));
    }

    public void Dispose() => _bed.Dispose();
}
