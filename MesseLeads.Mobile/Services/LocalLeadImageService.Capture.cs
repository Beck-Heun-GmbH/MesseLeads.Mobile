using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Kamera und Fotoauswahl. Getrennt vom Rest des Dienstes, weil nur dieser
/// Teil das Geraet braucht.
/// </summary>
public sealed partial class LocalLeadImageService
{
    public async Task<LocalLeadImage?> AddBusinessCardPhotoAsync(
        Guid leadLocalId,
        string imageType = BusinessCardImageType)
    {
#if DEMO
        try
        {
            return await SaveImageAsync(
                leadLocalId,
                () => FileSystem.OpenAppPackageFileAsync("Demo/visitenkarte.jpg"),
                imageType);
        }
        catch (Exception ex)
        {
            Demo.DemoTour.Log("DEMO Foto speichern fehlgeschlagen: " + ex);
            throw;
        }
#else
        var status = await Permissions.CheckStatusAsync<Permissions.Camera>();

        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.Camera>();
        }

        if (status != PermissionStatus.Granted)
        {
            throw new InvalidOperationException(
                LocalizationService.Current.Get("Photo_CameraPermissionDenied"));
        }

        FileResult? photo;

        try
        {
            photo = await MediaPicker.CapturePhotoAsync(new MediaPickerOptions
            {
                Title = LocalizationService.Current.Get("Start_PhotoTitle")
            });
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                LocalizationService.Current.Format("Photo_CameraFailedFormat", ex.Message),
                ex);
        }

        if (photo is null)
        {
            return null;
        }

        return await SaveImageAsync(leadLocalId, photo.OpenReadAsync, imageType);
#endif
    }

    public async Task<LocalLeadImage?> PickBusinessCardPhotoAsync(
        Guid leadLocalId,
        string imageType = BusinessCardImageType)
    {
#if DEMO
        try
        {
            return await SaveImageAsync(
                leadLocalId,
                () => FileSystem.OpenAppPackageFileAsync("Demo/visitenkarte.jpg"),
                imageType);
        }
        catch (Exception ex)
        {
            Demo.DemoTour.Log("DEMO Foto speichern fehlgeschlagen: " + ex);
            throw;
        }
#else
        var photos = await MediaPicker.PickPhotosAsync(new MediaPickerOptions
        {
            Title = LocalizationService.Current.Get("Photo_PickTitle")
        });

        // Der Wizard verarbeitet je Kartenseite genau ein Bild.
        var photo = photos?.FirstOrDefault();

        if (photo is null)
        {
            return null;
        }

        return await SaveImageAsync(leadLocalId, photo.OpenReadAsync, imageType);
#endif
    }
}
