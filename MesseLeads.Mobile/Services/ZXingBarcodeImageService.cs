#if ANDROID
using Android.Graphics;
using ZXing;
using ZXing.Common;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Liest Barcodes aus Bilddateien mit ZXing. Das Bild wird vorher
/// heruntergerechnet: ein Kamerafoto hat zwoelf Megapixel, der Dekoder braucht
/// davon einen Bruchteil, und die Pixelumwandlung waere sonst der mit Abstand
/// langsamste Teil.
/// </summary>
public sealed class ZXingBarcodeImageService : IBarcodeImageService
{
    private const int MaximumEdgeLength = 2400;

    private static readonly BarcodeFormat[] SupportedFormats =
    [
        BarcodeFormat.QR_CODE,
        BarcodeFormat.DATA_MATRIX,
        BarcodeFormat.AZTEC
    ];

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

                var image = ReadLuminance(imagePath);
                if (image is null)
                {
                    return [];
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Beim Standbild darf es gruendlich sein. Anders als im
                // Live-Bild zaehlt hier nicht die Bildrate, sondern dass die
                // vorhandenen Codes gefunden werden.
                var reader = new BarcodeReaderGeneric
                {
                    AutoRotate = true,
                    Options = new DecodingOptions
                    {
                        TryHarder = true,
                        PossibleFormats = SupportedFormats
                    }
                };

                var results = reader.DecodeMultiple(CreateSource(image.Value, inverted: false));

                // Helle Codes auf dunklem Grund stehen auf Messeausweisen
                // regelmaessig und scheitern am normalen Durchlauf.
                if (results is null || results.Length == 0)
                {
                    results = reader.DecodeMultiple(CreateSource(image.Value, inverted: true));
                }

                return results?
                    .Select(result => result.Text)
                    .Where(text => !string.IsNullOrWhiteSpace(text))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray() ?? [];
            },
            cancellationToken);
    }

    private static RGBLuminanceSource CreateSource(LuminanceImage image, bool inverted)
    {
        var pixels = image.Pixels;

        if (inverted)
        {
            pixels = new byte[image.Pixels.Length];

            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index] = (byte)(255 - image.Pixels[index]);
            }
        }

        return new RGBLuminanceSource(
            pixels,
            image.Width,
            image.Height,
            RGBLuminanceSource.BitmapFormat.Gray8);
    }

    private static LuminanceImage? ReadLuminance(string imagePath)
    {
        using var boundsOptions = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeFile(imagePath, boundsOptions);

        using var options = new BitmapFactory.Options
        {
            InSampleSize = CalculateSampleSize(boundsOptions.OutWidth, boundsOptions.OutHeight),
            InPreferredConfig = Bitmap.Config.Argb8888
        };

        using var bitmap = BitmapFactory.DecodeFile(imagePath, options);
        if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0)
        {
            return null;
        }

        var width = bitmap.Width;
        var height = bitmap.Height;
        var argb = new int[width * height];
        bitmap.GetPixels(argb, 0, width, 0, 0, width, height);

        var luminance = new byte[argb.Length];

        for (var index = 0; index < argb.Length; index++)
        {
            var pixel = argb[index];
            var red = (pixel >> 16) & 0xFF;
            var green = (pixel >> 8) & 0xFF;
            var blue = pixel & 0xFF;

            // Ganzzahlige Variante von 0,299 R + 0,587 G + 0,114 B.
            luminance[index] = (byte)((red * 306 + green * 601 + blue * 117) >> 10);
        }

        return new LuminanceImage(luminance, width, height);
    }

    private static int CalculateSampleSize(int width, int height)
    {
        var longestEdge = Math.Max(width, height);
        var sampleSize = 1;

        while (longestEdge / sampleSize > MaximumEdgeLength)
        {
            sampleSize *= 2;
        }

        return sampleSize;
    }

    private readonly record struct LuminanceImage(byte[] Pixels, int Width, int Height);
}
#endif
