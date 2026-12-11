using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Haelt die Wartezeiten nach einem fehlgeschlagenen Upload fest.
/// </summary>
public sealed class SyncBackoffTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    public void GetDelay_SteigtMitDerZahlDerVersuche(int retryCount, int expectedMinutes)
    {
        Assert.Equal(
            TimeSpan.FromMinutes(expectedMinutes),
            SyncBackoff.GetDelay(retryCount));
    }

    [Fact]
    public void GetDelay_DeckeltBeiVierStunden()
    {
        Assert.Equal(TimeSpan.FromHours(4), SyncBackoff.GetDelay(5));
        Assert.Equal(TimeSpan.FromHours(4), SyncBackoff.GetDelay(99));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void GetDelay_UnplausibleZaehler_LiefernDieKuerzesteWartezeit(int retryCount)
    {
        Assert.Equal(TimeSpan.FromMinutes(1), SyncBackoff.GetDelay(retryCount));
    }

    [Fact]
    public void GetNextRetryUtc_RechnetAbJetzt()
    {
        Assert.Equal(Now.AddMinutes(5), SyncBackoff.GetNextRetryUtc(2, Now));
    }

    [Fact]
    public void IsDue_OhneSperre_IstFaellig()
    {
        Assert.True(SyncBackoff.IsDue(null, Now));
    }

    [Fact]
    public void IsDue_AbgelaufeneSperre_IstFaellig()
    {
        Assert.True(SyncBackoff.IsDue(Now.AddSeconds(-1), Now));
        Assert.True(SyncBackoff.IsDue(Now, Now));
    }

    [Fact]
    public void IsDue_LaufendeSperre_IstNichtFaellig()
    {
        Assert.False(SyncBackoff.IsDue(Now.AddMinutes(1), Now));
    }
}

/// <summary>
/// Haelt die Beschriftung der offenen Uploads fest - frueher eine einzige
/// Summe aus Leads und Fotos, die zu nichts passte.
/// </summary>
public sealed class PendingUploadCountsTests
{
    [Fact]
    public void Describe_LeadsUndFotos_NenntBeides()
    {
        Assert.Equal("3 Leads und 2 Fotos", new PendingUploadCounts(3, 2).Describe(AppLanguage.German));
        Assert.Equal("3 leads and 2 photos", new PendingUploadCounts(3, 2).Describe(AppLanguage.English));
    }

    [Fact]
    public void Describe_JeEines_StehtInEinzahl()
    {
        Assert.Equal("1 Lead und 1 Foto", new PendingUploadCounts(1, 1).Describe(AppLanguage.German));
        Assert.Equal("1 lead and 1 photo", new PendingUploadCounts(1, 1).Describe(AppLanguage.English));
    }

    [Theory]
    [InlineData(4, 0, "4 Leads")]
    [InlineData(0, 4, "4 Fotos")]
    public void Describe_NurEineArt_LaesstDieAndereWeg(int leads, int images, string expected)
    {
        Assert.Equal(expected, new PendingUploadCounts(leads, images).Describe(AppLanguage.German));
    }

    [Fact]
    public void Describe_NichtsOffen_LiefertLeerenText()
    {
        Assert.Equal("", PendingUploadCounts.Empty.Describe(AppLanguage.German));
        Assert.False(PendingUploadCounts.Empty.HasAny);
    }

    [Fact]
    public void Total_ZaehltBeideArten()
    {
        Assert.Equal(5, new PendingUploadCounts(3, 2).Total);
    }
}
