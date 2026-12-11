using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

public sealed class OfflineLoginGuardTests
{
    private static readonly DateTime Start = new(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ErsteFehlversuche_SperrenNicht()
    {
        var guard = new OfflineLoginGuard();

        for (var i = 0; i < OfflineLoginGuard.FreeAttempts - 1; i++)
        {
            guard.RegisterFailure(Start);
        }

        Assert.False(guard.IsLockedAt(Start));
    }

    [Fact]
    public void LetzterFreierFehlversuch_SperrtEineMinute()
    {
        var guard = new OfflineLoginGuard();

        for (var i = 0; i < OfflineLoginGuard.FreeAttempts; i++)
        {
            guard.RegisterFailure(Start);
        }

        Assert.True(guard.IsLockedAt(Start.AddSeconds(59)));
        Assert.False(guard.IsLockedAt(Start.AddMinutes(1)));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(7, 4)]
    [InlineData(11, 60)]
    [InlineData(40, 60)]
    public void Sperre_VerdoppeltSichBisZurObergrenze(int failures, int expectedMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), OfflineLoginGuard.LockoutFor(failures));
    }

    [Fact]
    public void Erfolg_HebtSperreUndZaehlerAuf()
    {
        var guard = new OfflineLoginGuard();

        for (var i = 0; i < OfflineLoginGuard.FreeAttempts; i++)
        {
            guard.RegisterFailure(Start);
        }

        guard.RegisterSuccess(Start.AddMinutes(2));

        Assert.Equal(0, guard.FailedAttempts);
        Assert.False(guard.IsLockedAt(Start.AddMinutes(2)));
    }

    [Fact]
    public void ZurueckgestellteUhr_ZaehltNicht()
    {
        var guard = new OfflineLoginGuard();
        guard.Observe(Start.AddDays(10));

        Assert.Equal(Start.AddDays(10), guard.EffectiveNow(Start.AddDays(5)));
    }

    [Fact]
    public void ZurueckgestellteUhr_VerlaengertOfflineFristNicht()
    {
        var credential = new OfflineLoginCredential { LastOnlineLoginUtc = Start };
        var guard = new OfflineLoginGuard();

        // Am zehnten Tag lief die App, danach wurde die Uhr auf Tag fuenf gestellt.
        guard.Observe(Start.AddDays(10));
        var backdated = Start.AddDays(5);

        Assert.False(credential.IsExpiredAt(backdated));
        Assert.True(credential.IsExpiredAt(guard.EffectiveNow(backdated)));
    }

    [Fact]
    public void ZurueckgestellteUhr_VerkuerztSperreNicht()
    {
        var guard = new OfflineLoginGuard();

        for (var i = 0; i < OfflineLoginGuard.FreeAttempts; i++)
        {
            guard.RegisterFailure(Start);
        }

        Assert.True(guard.IsLockedAt(Start.AddHours(-3)));
    }

    [Fact]
    public void OnlineAnmeldung_SetztVorgestellteUhrZurueck()
    {
        var guard = new OfflineLoginGuard();
        guard.Observe(Start.AddYears(1));

        guard.ResetAfterOnlineLogin(Start);

        Assert.Equal(Start, guard.EffectiveNow(Start));
        Assert.Equal(0, guard.FailedAttempts);
    }
}
