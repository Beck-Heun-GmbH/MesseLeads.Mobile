using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Tests.Fakes;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Vier Stunden ohne Bedienung beenden die Sitzung - auf den geteilten
/// Geraeten am Stand. Die Tagesgrenze bleibt davon unberuehrt.
/// </summary>
public sealed class SessionInactivityTests : IDisposable
{
    private readonly ServiceTestBed _bed = new();

    private Task SignInAsync() => _bed.Session.SaveLoginAsync(
        new MobileLoginResponse { Success = true, Token = "sitzung", UserId = 7 },
        "Benutzer");

    private Task SetAsync(string key, DateTime utc) => _bed.SecureStore.SetAsync(key, utc.ToString("O"));

    [Fact]
    public async Task FrischeAnmeldung_LaeuftNachVierStundenOhneBedienungAb()
    {
        var before = DateTime.UtcNow;
        await SignInAsync();

        var expiry = await _bed.Session.GetExpirationUtcAsync();

        Assert.NotNull(expiry);
        Assert.InRange(expiry.Value, before.AddHours(4), DateTime.UtcNow.AddHours(4));
        Assert.True(await _bed.Session.HasValidSessionAsync());
    }

    [Fact]
    public async Task FuenfStundenUnbenutzt_SitzungIstAbgelaufen()
    {
        await SignInAsync();
        await SetAsync("last_activity_utc", DateTime.UtcNow.AddHours(-5));

        Assert.False(await _bed.Session.HasValidSessionAsync());
        Assert.False(await _bed.Session.IsUnlockedAsync());
    }

    [Fact]
    public async Task Bedienung_SchiebtAblaufHinaus_AberNichtUeberDieTagesgrenze()
    {
        await SignInAsync();
        await SetAsync("login_utc", DateTime.UtcNow.AddHours(-22));

        await _bed.Session.RecordActivityAsync(DateTime.UtcNow);
        var expiry = await _bed.Session.GetExpirationUtcAsync();

        // Ohne Tagesgrenze waeren es vier Stunden ab jetzt, so nur noch zwei.
        Assert.NotNull(expiry);
        Assert.True(expiry.Value < DateTime.UtcNow.AddHours(2.1));
        Assert.True(expiry.Value > DateTime.UtcNow.AddHours(1.9));
    }

    [Fact]
    public async Task SitzungAusAltemAppStand_ZaehltDieAnmeldungAlsLetzteBedienung()
    {
        await SignInAsync();
        _bed.SecureStore.Remove("last_activity_utc");
        await SetAsync("login_utc", DateTime.UtcNow.AddHours(-5));

        Assert.False(await _bed.Session.HasValidSessionAsync());
    }

    [Fact]
    public async Task OfflineSitzung_LaeuftEbensoNachVierStundenAb()
    {
        var credential = new OfflineLoginCredential
        {
            UserId = 7,
            DisplayName = "Benutzer",
            LastOnlineLoginUtc = DateTime.UtcNow.AddDays(-2)
        };
        await _bed.Session.SaveOfflineSessionAsync(credential);
        Assert.True(await _bed.Session.IsUnlockedAsync());

        await SetAsync("last_activity_utc", DateTime.UtcNow.AddHours(-4).AddMinutes(-1));

        Assert.False(await _bed.Session.IsUnlockedAsync());
    }

    [Fact]
    public async Task Beruehrung_WirdVermerkt_UndVerlaengert()
    {
        await SignInAsync();
        await SetAsync("last_activity_utc", DateTime.UtcNow.AddHours(-3));
        var tracker = new UserActivityTracker(_bed.Session);

        tracker.Touch();
        await tracker.FlushAsync();

        var expiry = await _bed.Session.GetExpirationUtcAsync();
        Assert.True(expiry > DateTime.UtcNow.AddHours(3.9));
    }

    [Fact]
    public async Task Beruehrung_HoltAbgelaufeneSitzungNichtZurueck()
    {
        await SignInAsync();
        await SetAsync("last_activity_utc", DateTime.UtcNow.AddHours(-5));
        var tracker = new UserActivityTracker(_bed.Session);

        tracker.Touch();
        await tracker.FlushAsync();

        Assert.False(await _bed.Session.HasValidSessionAsync());
    }

    [Fact]
    public async Task Abmelden_LoeschtDieLetzteBedienung()
    {
        await SignInAsync();

        _bed.Session.EndSession();

        Assert.Null(await _bed.SecureStore.GetAsync("last_activity_utc"));
    }

    public void Dispose() => _bed.Dispose();
}
