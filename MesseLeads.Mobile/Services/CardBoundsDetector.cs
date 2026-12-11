using MesseLeads.Mobile.Models;
#if IOS || MACCATALYST
using Foundation;
using Vision;
#endif

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Sucht den Rand der Visitenkarte im Foto, damit der Zuschnittrahmen
/// gleich richtig sitzt.
/// </summary>
/// <remarks>
/// Nur ein Vorschlag: Der Benutzer sieht den Rahmen und kann ihn wie bisher
/// verschieben. Findet die Erkennung nichts Kartenaehnliches, bleibt der
/// gewohnte Rahmen stehen.
/// </remarks>
public interface ICardBoundsDetector
{
    Task<CropBounds?> DetectAsync(string imagePath, CancellationToken cancellationToken = default);
}

/// <summary>Fuer Plattformen ohne eigene Erkennung.</summary>
public sealed class NoCardBoundsDetector : ICardBoundsDetector
{
    public Task<CropBounds?> DetectAsync(string imagePath, CancellationToken cancellationToken = default) =>
        Task.FromResult<CropBounds?>(null);
}

#if IOS || MACCATALYST
/// <summary>
/// Kartenrand ueber die Rechteckerkennung von Apple Vision, ganz auf dem Geraet.
/// </summary>
public sealed class AppleCardBoundsDetector : ICardBoundsDetector
{
    public Task<CropBounds?> DetectAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return Task.FromResult<CropBounds?>(null);
        }

        return Task.Run(CropBounds? () =>
        {
            try
            {
                using var imageUrl = NSUrl.FromFilename(imagePath);
                CropBounds? found = null;

                using var request = new VNDetectRectanglesRequest((visionRequest, error) =>
                {
                    if (error is not null)
                    {
                        return;
                    }

                    var best = visionRequest
                        .GetResults<VNRectangleObservation>()
                        ?.OrderByDescending(x => x.BoundingBox.Width * x.BoundingBox.Height)
                        .FirstOrDefault();

                    if (best is not null)
                    {
                        var box = best.BoundingBox;
                        found = CropBounds.FromBottomLeftBox(box.X, box.Y, box.Width, box.Height);
                    }
                })
                {
                    // Seitenverhaeltnis kurze zu langer Seite. Eine Karte liegt
                    // bei etwa 0,65; schraeg fotografiert weicht es ab.
                    MinimumAspectRatio = 0.4f,
                    MaximumAspectRatio = 0.95f,
                    MinimumSize = 0.3f,
                    MinimumConfidence = 0.7f,
                    QuadratureTolerance = 25f,
                    MaximumObservations = 3
                };

                using var handler = new VNImageRequestHandler(imageUrl, new VNImageOptions());

                return handler.Perform([request], out var performError) && performError is null
                    ? found
                    : null;
            }
            catch (Exception)
            {
                // Ein Vorschlag, der scheitert, ist einfach keiner.
                return null;
            }
        }, cancellationToken);
    }
}
#endif
