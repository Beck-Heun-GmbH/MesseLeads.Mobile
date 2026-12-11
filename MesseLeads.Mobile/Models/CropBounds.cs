namespace MesseLeads.Mobile.Models;

/// <summary>
/// Ein Zuschnitt in Anteilen des Bildes, von oben links gezaehlt.
/// </summary>
public readonly record struct CropBounds(double Left, double Top, double Right, double Bottom)
{
    /// <summary>Rand um die erkannte Karte, damit keine Kante abgeschnitten wird.</summary>
    public const double Margin = 0.02d;

    /// <summary>
    /// Kleinste Flaeche, die als Karte gilt. Darunter ist es eher ein Logo,
    /// ein Kasten auf der Karte oder ein Bildschirm im Hintergrund - und der
    /// Rahmen wuerde die Karte beschneiden.
    /// </summary>
    public const double MinArea = 0.15d;

    /// <summary>
    /// Macht aus einem Rechteck der Bilderkennung einen Zuschnitt.
    /// </summary>
    /// <remarks>
    /// Die Bilderkennung zaehlt von unten links, der Zuschnitt von oben links.
    /// Das Rechteck umschliesst alle vier Ecken der Karte, auch wenn sie
    /// schraeg fotografiert ist; so faellt nichts heraus.
    /// </remarks>
    /// <returns><c>null</c>, wenn das Rechteck nicht nach einer Karte aussieht.</returns>
    public static CropBounds? FromBottomLeftBox(double x, double y, double width, double height)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) ||
            !double.IsFinite(width) || !double.IsFinite(height) ||
            width <= 0 || height <= 0 ||
            width * height < MinArea)
        {
            return null;
        }

        var left = Math.Clamp(x - Margin, 0d, 1d);
        var right = Math.Clamp(x + width + Margin, 0d, 1d);
        var top = Math.Clamp(1d - (y + height) - Margin, 0d, 1d);
        var bottom = Math.Clamp(1d - y + Margin, 0d, 1d);

        return new CropBounds(left, top, right, bottom);
    }
}
