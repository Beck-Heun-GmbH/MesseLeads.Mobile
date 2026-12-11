using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Der erkannte Kartenrand wird zum Zuschnittrahmen - von unten links nach
/// oben links gedreht, mit etwas Rand, und nur, wenn er nach einer Karte aussieht.
/// </summary>
public sealed class CropBoundsTests
{
    [Fact]
    public void Rechteck_WirdVonUntenLinksNachObenLinksUmgerechnet_MitRand()
    {
        // Karte in der oberen Bildhaelfte: Vision zaehlt y von unten.
        var bounds = CropBounds.FromBottomLeftBox(0.2, 0.5, 0.6, 0.4);

        Assert.NotNull(bounds);
        Assert.Equal(0.18, bounds.Value.Left, 6);
        Assert.Equal(0.82, bounds.Value.Right, 6);
        Assert.Equal(0.08, bounds.Value.Top, 6);
        Assert.Equal(0.52, bounds.Value.Bottom, 6);
    }

    [Fact]
    public void RandAmBildrand_BleibtImBild()
    {
        var bounds = CropBounds.FromBottomLeftBox(0, 0, 1, 1);

        Assert.Equal(new CropBounds(0, 0, 1, 1), bounds);
    }

    [Theory]
    [InlineData(0.1, 0.1, 0.3, 0.3)]   // zu klein: eher ein Logo als die Karte
    [InlineData(0.1, 0.1, 0, 0.5)]
    [InlineData(double.NaN, 0.1, 0.5, 0.5)]
    public void KeineKarte_LiefertNichts(double x, double y, double width, double height) =>
        Assert.Null(CropBounds.FromBottomLeftBox(x, y, width, height));
}
