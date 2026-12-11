#if IOS || MACCATALYST
using CoreGraphics;
using Foundation;
using UIKit;
#endif
#if ANDROID
using AndroidBitmap = Android.Graphics.Bitmap;
using AndroidBitmapFactory = Android.Graphics.BitmapFactory;
using AndroidExif = Android.Media.ExifInterface;
using AndroidMatrix = Android.Graphics.Matrix;
#endif
using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

public sealed partial class LocalLeadImageService
{
    /// <summary>Vorderseite der Visitenkarte - die Seite, die ausgewertet wird.</summary>
    public const string BusinessCardImageType = "BusinessCard";

    /// <summary>
    /// Rueckseite der Visitenkarte.
    /// </summary>
    /// <remarks>
    /// Bewusst ein eigener Bildtyp und nicht ein zweites Bild vom Typ
    /// <see cref="BusinessCardImageType"/>: Zuschnitt, Analyse und die Vorschau
    /// in der Entwurfsliste greifen jeweils das juengste Bild ihres Typs ab.
    /// Unter gleichem Typ wuerde die Rueckseite die Vorderseite dort verdraengen.
    /// </remarks>
    public const string BusinessCardBackImageType = "BusinessCardBack";

    private const int MaxUploadImageEdge = 1800;
    private const float UploadJpegQuality = 0.78f;
    private const double MinCropFraction = 0.05d;
    private readonly LocalDatabaseService _databaseService;

    private readonly IAppPaths _paths;

    public LocalLeadImageService(LocalDatabaseService databaseService, IAppPaths paths)
    {
        _databaseService = databaseService;
        _paths = paths;
    }

    public async Task<List<LocalLeadImage>> GetPendingUploadForLeadAsync(Guid leadLocalId)
    {
        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLeadImage>()
            .Where(x => x.LeadLocalId == leadLocalId && x.SyncStatus == "Pending")
            .OrderBy(x => x.CreatedUtc)
            .ToListAsync();
    }

    /// <summary>
    /// Je Lead der Pfad des neuesten Fotos der Kartenvorderseite, das noch auf
    /// dem Geraet liegt.
    /// </summary>
    /// <remarks>
    /// Fuer die Vorschaubilder in der Entwurfsliste. Einzeln abgefragt waere
    /// das eine Datenbankabfrage pro Karte - bei 40 Entwuerfen 40 Rundreisen,
    /// nur um die Liste zu zeichnen.
    ///
    /// Beschraenkt auf <c>Pending</c>: Nach dem Upload loescht
    /// <see cref="MarkSyncedAsync"/> die Datei, der Datensatz bleibt. Ein
    /// anderer Status heisst also, dass es nichts mehr anzuzeigen gibt.
    /// </remarks>
    public async Task<Dictionary<Guid, string>> GetPreviewPathsAsync(
        IReadOnlyCollection<Guid> leadLocalIds)
    {
        if (leadLocalIds.Count == 0)
        {
            return [];
        }

        var db = await _databaseService.GetDatabaseAsync();

        var images = await db.Table<LocalLeadImage>()
            .Where(x => x.ImageType == BusinessCardImageType && x.SyncStatus == "Pending")
            .OrderBy(x => x.CreatedUtc)
            .ToListAsync();

        var wanted = leadLocalIds.ToHashSet();
        var previews = new Dictionary<Guid, string>();

        foreach (var image in images)
        {
            if (!wanted.Contains(image.LeadLocalId) ||
                string.IsNullOrWhiteSpace(image.LocalFilePath) ||
                !File.Exists(image.LocalFilePath))
            {
                continue;
            }

            // Aufsteigend sortiert, also gewinnt der jeweils letzte Treffer.
            previews[image.LeadLocalId] = image.LocalFilePath;
        }

        return previews;
    }

    public async Task<LocalLeadImage?> GetLatestBusinessCardImageAsync(
        Guid leadLocalId,
        string imageType = BusinessCardImageType)
    {
        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLeadImage>()
            .Where(x => x.LeadLocalId == leadLocalId && x.ImageType == imageType)
            .OrderByDescending(x => x.CreatedUtc)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Entfernt aeltere, noch nicht hochgeladene Bilder desselben Typs.
    /// </summary>
    /// <remarks>
    /// Eine Seite der Karte darf erneut aufgenommen werden, etwa weil die erste
    /// Aufnahme unscharf war. Ohne dieses Aufraeumen lieferte jeder Versuch ein
    /// weiteres Bild an den Server, und im Portal haengen drei Rueckseiten
    /// derselben Karte am Lead.
    ///
    /// Bereits hochgeladene Bilder bleiben unangetastet: die liegen am Server,
    /// und die lokale Datei ist dort ohnehin schon geloescht.
    /// </remarks>
    public async Task DeleteOtherPendingAsync(Guid leadLocalId, string imageType, Guid keepImageId)
    {
        var db = await _databaseService.GetDatabaseAsync();

        var outdated = await db.Table<LocalLeadImage>()
            .Where(x => x.LeadLocalId == leadLocalId &&
                x.ImageType == imageType &&
                x.SyncStatus == "Pending" &&
                x.LocalImageId != keepImageId)
            .ToListAsync();

        foreach (var image in outdated)
        {
            await DeleteAsync(image);
        }
    }

    /// <summary>
    /// Legt ein Kartenfoto aus einem Datenstrom ab und traegt es ein.
    /// </summary>
    /// <remarks>
    /// Kamera und Fotoauswahl stehen in LocalLeadImageService.Capture.cs. Sie
    /// brauchen das Geraet; das Ablegen selbst nicht, und so laesst es sich
    /// ohne Geraet pruefen.
    /// </remarks>
    internal async Task<LocalLeadImage> SaveImageAsync(
        Guid leadLocalId,
        Func<Task<Stream>> openSource,
        string imageType)
    {
        var imagesDir = Path.Combine(_paths.DataDirectory, "lead-images");
        Directory.CreateDirectory(imagesDir);
        BackupExclusion.Exclude(imagesDir);

        var fileName = $"{leadLocalId:N}_{Guid.NewGuid():N}.jpg";
        var targetPath = Path.Combine(imagesDir, fileName);

        await using (var sourceStream = await openSource())
        {
            await SaveOptimizedImageAsync(sourceStream, targetPath);
        }

        var image = new LocalLeadImage
        {
            LocalImageId = Guid.NewGuid(),
            LeadLocalId = leadLocalId,
            LocalFilePath = targetPath,
            ImageType = imageType,
            SyncStatus = "Pending",
            CreatedUtc = DateTime.UtcNow
        };

        var db = await _databaseService.GetDatabaseAsync();
        await db.InsertAsync(image);

        return image;
    }

    /// <summary>
    /// Liefert das Seitenverhaeltnis (Breite geteilt durch Hoehe) eines Fotos,
    /// oder <c>null</c>, wenn es sich nicht bestimmen laesst.
    /// </summary>
    /// <remarks>
    /// Der Zuschnitt-Schritt braucht das, um seine Auswahlflaeche exakt auf das
    /// dargestellte Bild zu legen. Liegt die Flaeche daneben, meint der
    /// Benutzer einen anderen Ausschnitt als den, der geschnitten wird.
    ///
    /// Gelesen werden nur die Kopfdaten, das Foto landet nicht im Speicher.
    /// </remarks>
    public static Task<double?> GetAspectRatioAsync(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return Task.FromResult<double?>(null);
        }

        // Rueckgabetyp ausdruecklich am Lambda: Auf Zielplattformen ohne eigenen
        // Zweig besteht der Rumpf nur aus "return null", und null passt sowohl
        // auf double? als auch auf Task<double?>. Der Aufruf waere dann
        // mehrdeutig zwischen den beiden Task.Run-Ueberladungen (CS0121).
        return Task.Run(double? () =>
        {
            try
            {
#if IOS || MACCATALYST
                // Size statt CGImage: bereits um die Orientierung korrigiert,
                // entspricht also dem, was das Image-Control anzeigt.
                using var image = UIImage.FromFile(imagePath);

                if (image is null || image.Size.Width <= 0 || image.Size.Height <= 0)
                {
                    return null;
                }

                return image.Size.Width / image.Size.Height;
#elif ANDROID
                var bounds = new AndroidBitmapFactory.Options { InJustDecodeBounds = true };
                AndroidBitmapFactory.DecodeFile(imagePath, bounds);

                if (bounds.OutWidth <= 0 || bounds.OutHeight <= 0)
                {
                    return null;
                }

                // BitmapFactory liefert die rohen Pixel, die Anzeige dreht nach
                // EXIF. Bei einer Vierteldrehung tauschen Breite und Hoehe.
                var rotation = ReadExifRotation(imagePath);
                var width = rotation is 90 or 270 ? bounds.OutHeight : bounds.OutWidth;
                var height = rotation is 90 or 270 ? bounds.OutWidth : bounds.OutHeight;

                return (double)width / height;
#else
                return null;
#endif
            }
            catch (Exception)
            {
                // Ohne Seitenverhaeltnis faellt die Ansicht auf die volle
                // Flaeche zurueck - schlechter, aber nicht kaputt.
                return null;
            }
        });
    }

    public async Task<List<LocalLeadImage>> GetForLeadAsync(Guid leadLocalId)
    {
        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLeadImage>()
            .Where(x => x.LeadLocalId == leadLocalId)
            .OrderByDescending(x => x.CreatedUtc)
            .ToListAsync();
    }

    public async Task<List<LocalLeadImage>> GetPendingUploadAsync()
    {
        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLeadImage>()
            .Where(x => x.SyncStatus == "Pending")
            .OrderBy(x => x.CreatedUtc)
            .ToListAsync();
    }

    /// <summary>
    /// Offene Fotos, deren Wartezeit nach einem Fehlschlag abgelaufen ist.
    /// </summary>
    public async Task<List<LocalLeadImage>> GetDueForUploadAsync(DateTime nowUtc)
    {
        var pending = await GetPendingUploadAsync();

        return pending
            .Where(x => SyncBackoff.IsDue(x.NextRetryUtc, nowUtc))
            .ToList();
    }

    public async Task MarkSyncedAsync(LocalLeadImage image, int serverImageId)
    {
        image.ServerImageId = serverImageId;
        image.SyncStatus = "Synced";
        image.SyncRetryCount = 0;
        image.NextRetryUtc = null;
        image.LastSyncError = null;

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(image);

        DeleteFileQuietly(image.LocalFilePath);
    }

    /// <summary>
    /// Vermerkt einen gescheiterten Upload und setzt die naechste Wartezeit.
    /// </summary>
    public async Task MarkSyncFailedAsync(LocalLeadImage image, string error)
    {
        image.SyncRetryCount++;
        image.LastSyncError = error;
        image.NextRetryUtc = SyncBackoff.GetNextRetryUtc(image.SyncRetryCount, DateTime.UtcNow);

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(image);
    }

    public async Task MarkMissingAsync(LocalLeadImage image)
    {
        image.SyncStatus = "Missing";

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(image);
    }

    /// <summary>
    /// Liest den aktuellen Stand eines Fotos aus der Datenbank.
    /// </summary>
    public async Task<LocalLeadImage?> GetAsync(Guid localImageId)
    {
        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLeadImage>()
            .FirstOrDefaultAsync(x => x.LocalImageId == localImageId);
    }

    /// <summary>
    /// Raeumt Fotodateien und Datensaetze auf, die zu nichts mehr gehoeren.
    /// </summary>
    /// <remarks>
    /// Entfernt werden:
    /// <list type="bullet">
    /// <item>Dateien in <c>lead-images</c>, auf die kein Datensatz zeigt - etwa
    /// nach einem Absturz zwischen Schreiben der Datei und dem Eintrag.</item>
    /// <item>Datensaetze, deren Lead nicht mehr existiert.</item>
    /// <item>Datensaetze mit Status <c>Missing</c>: Die Datei ist weg, es gibt
    /// nichts mehr hochzuladen.</item>
    /// </list>
    /// Fotos offener Leads - auch fremder Benutzer auf geteilten Geraeten -
    /// bleiben unangetastet. Dateien, die juenger als eine Stunde sind, ebenfalls:
    /// Sie koennten gerade erst geschrieben werden.
    /// </remarks>
    /// <returns>Zahl der entfernten Dateien und Datensaetze.</returns>
    public async Task<int> CleanUpOrphansAsync()
    {
        var db = await _databaseService.GetDatabaseAsync();
        var removed = 0;

        removed += await db.ExecuteAsync(
            "DELETE FROM LocalLeadImage WHERE SyncStatus = 'Missing' " +
            "OR LeadLocalId NOT IN (SELECT LocalId FROM LocalLead)");

        var imagesDir = Path.Combine(_paths.DataDirectory, "lead-images");

        if (!Directory.Exists(imagesDir))
        {
            return removed;
        }

        var knownPaths = (await db.Table<LocalLeadImage>().ToListAsync())
            .Select(x => x.LocalFilePath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var cutoffUtc = DateTime.UtcNow.AddHours(-1);

        foreach (var file in Directory.EnumerateFiles(imagesDir))
        {
            if (knownPaths.Contains(file) || File.GetLastWriteTimeUtc(file) > cutoffUtc)
            {
                continue;
            }

            if (DeleteFileQuietly(file))
            {
                removed++;
            }
        }

        return removed;
    }

    private static bool DeleteFileQuietly(string? path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                File.Delete(path);
                return true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Foto konnte nicht geloescht werden: {ex.Message}");
        }

        return false;
    }

    public async Task CropAsync(
        LocalLeadImage image,
        double left,
        double top,
        double right,
        double bottom)
    {
#if IOS || MACCATALYST || ANDROID
        if (!File.Exists(image.LocalFilePath))
        {
            throw new FileNotFoundException(LocalizationService.Current.Get("Photo_FileNotFound"), image.LocalFilePath);
        }

        var crop = NormalizeCropBounds(left, top, right, bottom);
        var directory = Path.GetDirectoryName(image.LocalFilePath) ?? _paths.DataDirectory;
        var tempPath = Path.Combine(directory, $"{Guid.NewGuid():N}.crop.jpg");

        try
        {
            // Dekodieren, Schneiden und Komprimieren dauern bei einem Kamerafoto
            // spuerbar. Auf dem UI-Thread stand die Oberflaeche so lange still.
            var sourcePath = image.LocalFilePath;
            await Task.Run(() =>
            {
#if IOS || MACCATALYST
                CropWithUIKit(sourcePath, tempPath, crop.Left, crop.Top, crop.Right, crop.Bottom);
#elif ANDROID
                CropWithAndroidBitmap(sourcePath, tempPath, crop.Left, crop.Top, crop.Right, crop.Bottom);
#endif
            });

            File.Move(tempPath, image.LocalFilePath, true);
            image.SyncStatus = "Pending";

            var db = await _databaseService.GetDatabaseAsync();
            await db.UpdateAsync(image);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
#else
        await Task.CompletedTask;
#endif
    }

    /// <summary>
    /// Dreht das Foto um eine Vierteldrehung im Uhrzeigersinn.
    /// </summary>
    /// <remarks>
    /// Die gedrehte Fassung bekommt einen neuen Dateinamen. Unter dem alten
    /// Pfad zeigte die Bildansicht weiter das ungedrehte Foto aus ihrem
    /// Zwischenspeicher.
    /// </remarks>
    public async Task RotateClockwiseAsync(LocalLeadImage image)
    {
#if IOS || MACCATALYST || ANDROID
        if (!File.Exists(image.LocalFilePath))
        {
            throw new FileNotFoundException(LocalizationService.Current.Get("Photo_FileNotFound"), image.LocalFilePath);
        }

        var sourcePath = image.LocalFilePath;
        var directory = Path.GetDirectoryName(sourcePath) ?? _paths.DataDirectory;
        var targetPath = Path.Combine(directory, $"{image.LeadLocalId:N}_{Guid.NewGuid():N}.jpg");

        try
        {
            await Task.Run(() =>
            {
#if IOS || MACCATALYST
                RotateWithUIKit(sourcePath, targetPath);
#elif ANDROID
                RotateWithAndroidBitmap(sourcePath, targetPath);
#endif
            });

            image.LocalFilePath = targetPath;
            image.SyncStatus = "Pending";

            var db = await _databaseService.GetDatabaseAsync();
            await db.UpdateAsync(image);
        }
        catch
        {
            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            throw;
        }

        try
        {
            File.Delete(sourcePath);
        }
        catch (IOException)
        {
            // Die alte Fassung haengt an keinem Datensatz mehr; bleibt sie
            // liegen, kostet das nur Platz.
        }
#else
        await Task.CompletedTask;
#endif
    }

    public async Task OptimizeExistingImageForUploadAsync(LocalLeadImage image)
    {
#if IOS || MACCATALYST || ANDROID
        if (!File.Exists(image.LocalFilePath))
        {
            return;
        }

        var fileInfo = new FileInfo(image.LocalFilePath);
        var extension = Path.GetExtension(image.LocalFilePath);

        if ((extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
             extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)) &&
            fileInfo.Length <= 5_000_000)
        {
            return;
        }

        var directory = Path.GetDirectoryName(image.LocalFilePath) ?? _paths.DataDirectory;
        var optimizedPath = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(image.LocalFilePath)}.jpg");
        var tempPath = Path.Combine(directory, $"{Guid.NewGuid():N}.upload.jpg");

        await using (var sourceStream = File.OpenRead(image.LocalFilePath))
        {
            await SaveOptimizedImageAsync(sourceStream, tempPath);
        }

        if (!string.Equals(image.LocalFilePath, optimizedPath, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(image.LocalFilePath))
        {
            File.Delete(image.LocalFilePath);
        }

        File.Move(tempPath, optimizedPath, true);
        image.LocalFilePath = optimizedPath;

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(image);
#else
        await Task.CompletedTask;
#endif
    }

    public async Task DeleteAsync(LocalLeadImage image)
    {
        var db = await _databaseService.GetDatabaseAsync();

        if (File.Exists(image.LocalFilePath))
        {
            File.Delete(image.LocalFilePath);
        }

        await db.DeleteAsync(image);
    }

    private static async Task SaveOptimizedImageAsync(Stream sourceStream, string targetPath)
    {
#if IOS || MACCATALYST
        using var buffer = new MemoryStream();
        await sourceStream.CopyToAsync(buffer);

        // Dekodieren und Verkleinern im Hintergrund, nicht auf dem UI-Thread.
        // Die JPEG-Daten gehen direkt aus NSData in die Datei, ohne weitere
        // Kopie als Byte-Array.
        await Task.Run(() =>
        {
            using var data = NSData.FromArray(buffer.ToArray());
            buffer.SetLength(0);

            using var sourceImage = UIImage.LoadFromData(data)
                ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));
            using var resizedImage = ResizeForUpload(sourceImage);
            using var jpegData = resizedImage.AsJPEG((nfloat)UploadJpegQuality)
                ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_EncodeFailed"));

            if (!jpegData.Save(targetPath, true, out var saveError))
            {
                throw new InvalidOperationException(
                    saveError?.LocalizedDescription
                    ?? LocalizationService.Current.Get("Photo_EncodeFailed"));
            }
        });
#elif ANDROID
        // BitmapFactory und ExifInterface lesen beide von einem Dateipfad, der
        // Aufrufer liefert aber einen Stream. Der Umweg ueber eine temporaere
        // Datei ist billiger als das Foto zweimal im Speicher zu halten.
        var sourcePath = targetPath + ".orig";

        try
        {
            await using (var tempStream = File.Create(sourcePath))
            {
                await sourceStream.CopyToAsync(tempStream);
            }

            await Task.Run(() => WriteResizedAndroidJpeg(sourcePath, targetPath));
        }
        finally
        {
            if (File.Exists(sourcePath))
            {
                File.Delete(sourcePath);
            }
        }
#else
        await using var targetStream = File.Create(targetPath);
        await sourceStream.CopyToAsync(targetStream);
#endif
    }

    private static (double Left, double Top, double Right, double Bottom) NormalizeCropBounds(
        double left,
        double top,
        double right,
        double bottom)
    {
        (left, right) = NormalizeRange(left, right);
        (top, bottom) = NormalizeRange(top, bottom);

        return (left, top, right, bottom);
    }

    private static (double Start, double End) NormalizeRange(double start, double end)
    {
        start = Math.Clamp(start, 0d, 1d);
        end = Math.Clamp(end, 0d, 1d);

        if (end < start)
        {
            (start, end) = (end, start);
        }

        if (end - start >= MinCropFraction)
        {
            return (start, end);
        }

        var center = (start + end) / 2d;
        start = center - MinCropFraction / 2d;
        end = center + MinCropFraction / 2d;

        if (start < 0d)
        {
            end -= start;
            start = 0d;
        }

        if (end > 1d)
        {
            start -= end - 1d;
            end = 1d;
        }

        return (Math.Clamp(start, 0d, 1d), Math.Clamp(end, 0d, 1d));
    }

#if IOS || MACCATALYST
    private static void CropWithUIKit(
        string sourcePath,
        string targetPath,
        double left,
        double top,
        double right,
        double bottom)
    {
        using var sourceImage = UIImage.FromFile(sourcePath)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));
        using var sourceCgImage = sourceImage.CGImage
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_CropFailed"));

        var cropRect = CreatePixelCropRect(
            (int)sourceCgImage.Width,
            (int)sourceCgImage.Height,
            left,
            top,
            right,
            bottom);

        using var croppedCgImage = sourceCgImage.WithImageInRect(cropRect)
            ?? throw new InvalidOperationException(
                LocalizationService.Current.Get("Photo_CropFailed"));
        using var croppedImage = UIImage.FromImage(croppedCgImage, 1, UIImageOrientation.Up);
        using var resizedImage = ResizeForUpload(croppedImage);
        using var jpegData = resizedImage.AsJPEG((nfloat)UploadJpegQuality)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_CropSaveFailed"));

        File.WriteAllBytes(targetPath, jpegData.ToArray());
    }

    private static void RotateWithUIKit(string sourcePath, string targetPath)
    {
        using var sourceImage = UIImage.FromFile(sourcePath)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));

        var size = sourceImage.Size;
        var targetSize = new CGSize(size.Height, size.Width);

        var format = UIGraphicsImageRendererFormat.DefaultFormat;
        format.Opaque = true;
        format.Scale = sourceImage.CurrentScale;

        using var renderer = new UIGraphicsImageRenderer(targetSize, format);
        using var rotated = renderer.CreateImage(context =>
        {
            // UIKit zaehlt von oben links; ein positiver Winkel dreht dort im
            // Uhrzeigersinn.
            var cg = context.CGContext;
            cg.TranslateCTM(targetSize.Width / 2, targetSize.Height / 2);
            cg.RotateCTM((nfloat)(Math.PI / 2));
            sourceImage.Draw(new CGRect(-size.Width / 2, -size.Height / 2, size.Width, size.Height));
        });

        using var jpegData = rotated.AsJPEG((nfloat)UploadJpegQuality)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_CropSaveFailed"));

        File.WriteAllBytes(targetPath, jpegData.ToArray());
    }

    private static CGRect CreatePixelCropRect(
        int imageWidth,
        int imageHeight,
        double left,
        double top,
        double right,
        double bottom)
    {
        var x = Math.Clamp((int)Math.Round(imageWidth * left), 0, imageWidth - 1);
        var y = Math.Clamp((int)Math.Round(imageHeight * top), 0, imageHeight - 1);
        var width = Math.Clamp((int)Math.Round(imageWidth * (right - left)), 1, imageWidth - x);
        var height = Math.Clamp((int)Math.Round(imageHeight * (bottom - top)), 1, imageHeight - y);

        return new CGRect(x, y, width, height);
    }

    private static UIImage ResizeForUpload(UIImage image)
    {
        var width = image.Size.Width;
        var height = image.Size.Height;
        var longestEdge = Math.Max(width, height);
        var scale = longestEdge > MaxUploadImageEdge
            ? MaxUploadImageEdge / longestEdge
            : 1d;

        var targetSize = new CGSize(
            Math.Max(1, width * scale),
            Math.Max(1, height * scale));

        var format = UIGraphicsImageRendererFormat.DefaultFormat;
        format.Opaque = true;
        format.Scale = (nfloat)1;

        using var renderer = new UIGraphicsImageRenderer(targetSize, format);

        return renderer.CreateImage(_ =>
        {
            image.Draw(new CGRect(0, 0, targetSize.Width, targetSize.Height));
        });
    }
#endif

#if ANDROID
    // EXIF-Orientierungswerte nach TIFF 6.0. Die Xamarin-Bindung benennt die
    // Konstanten je nach Version unterschiedlich, die Zahlen sind stabil.
    private const int ExifOrientationRotate180 = 3;
    private const int ExifOrientationRotate90 = 6;
    private const int ExifOrientationRotate270 = 8;

    /// <summary>
    /// Verkleinert ein Foto auf <see cref="MaxUploadImageEdge"/> und schreibt es
    /// als JPEG.
    /// </summary>
    /// <remarks>
    /// Die Kamera liefert das Bild haeufig in Sensorausrichtung und vermerkt die
    /// Drehung nur im EXIF-Header. Beim Neukodieren geht dieser Header verloren,
    /// deshalb wird die Drehung hier in die Pixel uebernommen. Ohne das landen
    /// Hochformataufnahmen liegend auf dem Server und der Zuschnitt im Wizard
    /// greift den falschen Bildbereich ab.
    /// </remarks>
    private static void WriteResizedAndroidJpeg(string sourcePath, string targetPath)
    {
        var bounds = new AndroidBitmapFactory.Options { InJustDecodeBounds = true };
        AndroidBitmapFactory.DecodeFile(sourcePath, bounds);

        if (bounds.OutWidth <= 0 || bounds.OutHeight <= 0)
        {
            throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));
        }

        var options = new AndroidBitmapFactory.Options
        {
            // Grob vorskalieren, damit nie das volle Kamerabild im Speicher landet.
            InSampleSize = CalculateInSampleSize(bounds.OutWidth, bounds.OutHeight)
        };

        using var decoded = AndroidBitmapFactory.DecodeFile(sourcePath, options)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));

        var rotation = ReadExifRotation(sourcePath);
        var scale = CalculateUploadScale(decoded.Width, decoded.Height, rotation);

        if (rotation == 0 && scale >= 1f)
        {
            WriteAndroidJpeg(decoded, targetPath);
            return;
        }

        using var matrix = new AndroidMatrix();

        if (rotation != 0)
        {
            matrix.PostRotate(rotation);
        }

        if (scale < 1f)
        {
            matrix.PostScale(scale, scale);
        }

        using var prepared = AndroidBitmap.CreateBitmap(
            decoded,
            0,
            0,
            decoded.Width,
            decoded.Height,
            matrix,
            true) ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_ResizeFailed"));

        WriteAndroidJpeg(prepared, targetPath);
    }

    private static void WriteAndroidJpeg(AndroidBitmap bitmap, string targetPath)
    {
        using var output = File.Create(targetPath);
        var jpegFormat = AndroidBitmap.CompressFormat.Jpeg
            ?? throw new InvalidOperationException(
                LocalizationService.Current.Get("Photo_JpegUnavailable"));

        if (!bitmap.Compress(jpegFormat, (int)(UploadJpegQuality * 100), output))
        {
            throw new InvalidOperationException(LocalizationService.Current.Get("Photo_EncodeFailed"));
        }
    }

    private static int CalculateInSampleSize(int width, int height)
    {
        var longestEdge = Math.Max(width, height);
        var sampleSize = 1;

        // Nur Zweierpotenzen, alles andere rundet BitmapFactory ohnehin ab. Eine
        // Stufe Reserve lassen, damit das anschliessende Skalieren noch glaettet.
        while (longestEdge / (sampleSize * 2) >= MaxUploadImageEdge)
        {
            sampleSize *= 2;
        }

        return sampleSize;
    }

    private static float CalculateUploadScale(int width, int height, int rotationDegrees)
    {
        // Nach einer Vierteldrehung tauschen Hoehe und Breite die Rollen.
        var swapsEdges = rotationDegrees is 90 or 270;
        var longestEdge = Math.Max(
            swapsEdges ? height : width,
            swapsEdges ? width : height);

        return longestEdge > MaxUploadImageEdge
            ? (float)MaxUploadImageEdge / longestEdge
            : 1f;
    }

    private static int ReadExifRotation(string sourcePath)
    {
        try
        {
            using var exif = new AndroidExif(sourcePath);

            return exif.GetAttributeInt(AndroidExif.TagOrientation, 1) switch
            {
                ExifOrientationRotate90 => 90,
                ExifOrientationRotate180 => 180,
                ExifOrientationRotate270 => 270,
                _ => 0
            };
        }
        catch (Exception)
        {
            // Ohne lesbares EXIF bleibt es bei der Ausrichtung der Pixeldaten.
            return 0;
        }
    }

    private static void CropWithAndroidBitmap(
        string sourcePath,
        string targetPath,
        double left,
        double top,
        double right,
        double bottom)
    {
        using var sourceBitmap = AndroidBitmapFactory.DecodeFile(sourcePath)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));

        var x = Math.Clamp((int)Math.Round(sourceBitmap.Width * left), 0, sourceBitmap.Width - 1);
        var y = Math.Clamp((int)Math.Round(sourceBitmap.Height * top), 0, sourceBitmap.Height - 1);
        var width = Math.Clamp((int)Math.Round(sourceBitmap.Width * (right - left)), 1, sourceBitmap.Width - x);
        var height = Math.Clamp((int)Math.Round(sourceBitmap.Height * (bottom - top)), 1, sourceBitmap.Height - y);

        using var croppedBitmap = AndroidBitmap.CreateBitmap(sourceBitmap, x, y, width, height);
        using var output = File.Create(targetPath);
        var jpegFormat = AndroidBitmap.CompressFormat.Jpeg
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_JpegUnavailable"));

        if (!croppedBitmap.Compress(jpegFormat, (int)(UploadJpegQuality * 100), output))
        {
            throw new InvalidOperationException(LocalizationService.Current.Get("Photo_CropSaveFailed"));
        }
    }

    private static void RotateWithAndroidBitmap(string sourcePath, string targetPath)
    {
        using var sourceBitmap = AndroidBitmapFactory.DecodeFile(sourcePath)
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_DecodeFailed"));

        using var matrix = new AndroidMatrix();
        matrix.PostRotate(90);

        using var rotated = AndroidBitmap.CreateBitmap(
            sourceBitmap, 0, 0, sourceBitmap.Width, sourceBitmap.Height, matrix, true);
        using var output = File.Create(targetPath);
        var jpegFormat = AndroidBitmap.CompressFormat.Jpeg
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Photo_JpegUnavailable"));

        if (!rotated.Compress(jpegFormat, (int)(UploadJpegQuality * 100), output))
        {
            throw new InvalidOperationException(LocalizationService.Current.Get("Photo_CropSaveFailed"));
        }
    }
#endif
}
