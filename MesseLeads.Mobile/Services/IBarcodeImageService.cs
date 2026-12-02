namespace MesseLeads.Mobile.Services;

/// <summary>
/// Liest einen Barcode aus einer Bilddatei. Dient als Rueckfalloption, wenn der
/// Live-Scan am Stand nicht zum Ziel kommt - etwa weil der Ausweis hinter Folie
/// steckt oder das Licht nicht mitspielt. Die Auswertung laeuft wie der
/// Live-Scan vollstaendig auf dem Geraet.
/// </summary>
public interface IBarcodeImageService
{
    /// <summary>
    /// Gibt an, ob auf dieser Plattform aus Bildern gelesen werden kann. Ist das
    /// nicht der Fall, blendet der Assistent die Schaltflaeche gar nicht erst ein.
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// Liefert den Inhalt des ersten gefundenen Codes oder <c>null</c>, wenn das
    /// Bild keinen lesbaren Code enthaelt.
    /// </summary>
    Task<string?> ReadFirstBarcodeAsync(
        string imagePath,
        CancellationToken cancellationToken = default);
}
