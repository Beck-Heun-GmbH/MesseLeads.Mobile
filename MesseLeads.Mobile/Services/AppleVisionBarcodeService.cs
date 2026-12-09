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

    public Task<IReadOnlyList<string>> ReadBarcodesAsync(
        string imagePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        return Task.Run<IReadOnlyList<string>>(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var imageUrl = NSUrl.FromFilename(imagePath);
                if (imageUrl is null)
                {
                    return [];
                }

                IReadOnlyList<string> payloads = [];

                using var request = new VNDetectBarcodesRequest((visionRequest, error) =>
                {
                    if (error is not null)
                    {
                        return;
                    }

                    var observations = visionRequest.GetResults<VNBarcodeObservation>() ?? [];

                    payloads = observations
                        .Select(observation => observation.PayloadStringValue)
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Distinct(StringComparer.Ordinal)
                        .ToArray()!;
                });

                using var handler = new VNImageRequestHandler(imageUrl, new VNImageOptions());
                handler.Perform([request], out _);

                return payloads;
            },
            cancellationToken);
    }
}
#endif
