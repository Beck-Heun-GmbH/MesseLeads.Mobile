namespace MesseLeads.Mobile.Services;

/// <summary>
/// Platzhalter fuer Plattformen ohne Bildauswertung. Meldet sich als nicht
/// unterstuetzt, damit der Assistent die Rueckfalloption ausblendet, statt sie
/// anzubieten und dann zu scheitern.
/// </summary>
public sealed class UnavailableBarcodeImageService : IBarcodeImageService
{
    public bool IsSupported => false;

    public Task<IReadOnlyList<string>> ReadBarcodesAsync(
        string imagePath,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);
}
