using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Prueft die Ableitung des Messetags aus dem Zeitraum der Messe.
/// </summary>
public sealed class TradeFairDayTests
{
    private static readonly DateOnly Start = new(2027, 1, 19);
    private static readonly DateOnly End = new(2027, 1, 23);

    [Theory]
    [InlineData(2027, 1, 19, 1)]
    [InlineData(2027, 1, 20, 2)]
    [InlineData(2027, 1, 23, 5)]
    public void Number_ImZeitraum_ZaehltAbErstemMessetag(int jahr, int monat, int tag, int erwartet)
    {
        var messetag = TradeFairDay.Number(Start, End, new DateOnly(jahr, monat, tag));

        Assert.Equal(erwartet, messetag);
    }

    [Theory]
    [InlineData(2027, 1, 18)]
    [InlineData(2027, 1, 24)]
    public void Number_AusserhalbDesZeitraums_IstLeer(int jahr, int monat, int tag)
    {
        var messetag = TradeFairDay.Number(Start, End, new DateOnly(jahr, monat, tag));

        Assert.Null(messetag);
    }

    [Fact]
    public void Number_OhneZeitraum_IstLeer()
    {
        Assert.Null(TradeFairDay.Number(null, null, Start));
        Assert.Null(TradeFairDay.Number(null, End, Start));
    }

    [Fact]
    public void Number_OhneEnddatum_GiltNurDerErsteTag()
    {
        Assert.Equal(1, TradeFairDay.Number(Start, null, Start));
        Assert.Null(TradeFairDay.Number(Start, null, Start.AddDays(1)));
    }

    [Fact]
    public void Number_UnplausiblerZeitraum_IstLeer()
    {
        // Ende vor Beginn: lieber kein Messetag als ein ausgedachter.
        Assert.Null(TradeFairDay.Number(End, Start, End));
    }
}
