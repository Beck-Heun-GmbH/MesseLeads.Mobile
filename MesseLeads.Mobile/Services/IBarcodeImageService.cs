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
    /// Liefert den Inhalt aller gefundenen Codes, in der Reihenfolge des
    /// jeweiligen Dekoders; eine leere Liste, wenn das Bild keinen lesbaren
    /// Code enthaelt.
    /// </summary>
    /// <remarks>
    /// Bewusst alle und nicht nur der erste: Auf der Rueckseite einer
    /// Visitenkarte stehen regelmaessig zwei Codes nebeneinander, etwa einer
    /// mit den Kontaktdaten und einer mit einem Link. Welchen der Dekoder
    /// zuerst findet, ist nicht vorhersagbar - gesucht wird aber der eine, der
    /// sich als Kontakt deuten laesst.
    /// </remarks>
    Task<IReadOnlyList<string>> ReadBarcodesAsync(
        string imagePath,
        CancellationToken cancellationToken = default);
}
