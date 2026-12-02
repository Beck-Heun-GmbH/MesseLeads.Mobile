#if IOS || MACCATALYST
using Foundation;
using Vision;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Liest Barcodes aus Bilddateien mit Apple Vision. Vision erkennt Codes auf
/// Standbildern deutlich zuverlaessiger als der Live-Dekoder und ist auf dem
/// Geraet ohnehin vorhanden - dieselbe Schnittstelle liest hier bereits den
/// Visitenkartentext. Es verlassen keine Bild- oder Kontaktdaten das Geraet.
/// </summary>
public sealed class AppleVisionBarcodeService : IBarcodeImageService
{
    public bool IsSupported => true;

    public Task<string?> ReadFirstBarcodeAsync(
        string imagePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return Task.FromResult<string?>(null);
        }

        return Task.Run<string?>(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var imageUrl = NSUrl.FromFilename(imagePath);
                if (imageUrl is null)
                {
                    return null;
                }

                string? payload = null;

                using var request = new VNDetectBarcodesRequest((visionRequest, error) =>
                {
                    if (error is not null)
                    {
                        return;
                    }

                    var observations = visionRequest.GetResults<VNBarcodeObservation>() ?? [];

                    payload = observations
                        .Select(observation => observation.PayloadStringValue)
                        .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                });

                using var handler = new VNImageRequestHandler(imageUrl, new VNImageOptions());
                handler.Perform([request], out _);

                return payload;
            },
            cancellationToken);
    }
}
#endif
