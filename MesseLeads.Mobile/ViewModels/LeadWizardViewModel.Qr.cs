using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// QR-Code: Scannen, aus Bild lesen, Kamerahilfen.
/// </summary>
public partial class LeadWizardViewModel
{
    public async Task AcceptQrCodeAsync(string? rawContent)
    {
        if (QrScanCompleted || string.IsNullOrWhiteSpace(rawContent))
        {
            return;
        }

        IsQrScannerActive = false;
        HasUnreadableQrContent = false;
        QrStatusText = Texts.Get("Qr_Detected");

        try
        {
            var parsed = _vCardParserService.Parse(rawContent);
            QrRawContent = parsed.RawContent;

            if (!parsed.HasContactData)
            {
                // Der Code wurde gelesen, nur nicht gedeutet. Statt den Scan zu
                // verwerfen, bekommt der Benutzer den Inhalt zu sehen und kann
                // ihn in die Notizen uebernehmen.
                HasUnreadableQrContent = true;
                QrStatusText = Texts.Get("Qr_NoKnownContactFormat");
                IsQrScannerActive = true;
                return;
            }

            MergeContactFields(ContactFields.From(parsed), ContactMergeMode.Code, ContactFieldSource.Code);

            QrScanCompleted = true;
            QrStatusText = Texts.Get("Qr_TakenOver");
            TurnOffQrCameraAids();
            SignalSuccessfulScan();

            await SaveAsync();

            if (_steps.Count > 0 &&
                StepIndex < _steps.Count - 1 &&
                _steps[StepIndex].Kind == LeadWizardStepKind.QrScan)
            {
                StepIndex++;
                UpdateStep();
                await EnsureCurrentStepDataLoadedAsync();
            }
        }
        catch (Exception ex)
        {
            QrScanCompleted = false;
            IsQrScannerActive = true;
            QrStatusText = Texts.Format("Qr_FailedFormat", ex.Message);
        }
    }

    /// <summary>
    /// Meldet, ob das Geraet ueberhaupt eine Kamera zum Scannen hat. Ohne diese
    /// Pruefung baut der Assistent eine Kameraansicht auf, die nie ein Bild
    /// liefert.
    /// </summary>
    public void SetQrScanSupport(bool supported)
    {
        IsQrCameraAvailable = supported;

        if (supported)
        {
            return;
        }

        IsQrScannerActive = false;
        QrStatusText = Texts.Get("Qr_NoCameraOnDevice");
    }

    public void SetQrPermissionState(bool granted)
    {
        IsQrPermissionDenied = !granted;

        if (QrScanCompleted)
        {
            IsQrScannerActive = false;
            return;
        }

        IsQrScannerActive = granted && ShowQrScanStep && IsQrCameraAvailable;

        if (!granted)
        {
            QrStatusText = Texts.Get("Qr_PermissionNeeded");
            return;
        }

        if (IsQrCameraAvailable)
        {
            QrStatusText = Texts.Get("Qr_HoldSteadyStatus");
        }
    }

    /// <summary>
    /// Der Scanner beginnt schnell und schaltet erst nach einigen Sekunden ohne
    /// Treffer auf die gruendliche Suche um. Diese Methode haelt nur den
    /// Hinweistext dazu aktuell.
    /// </summary>
    public void SetQrThoroughSearch(bool active)
    {
        if (IsQrThoroughSearchActive == active)
        {
            return;
        }

        IsQrThoroughSearchActive = active;

        if (active && !QrScanCompleted)
        {
            QrStatusText = Texts.Get("Qr_ThoroughSearch");
        }
    }

    [RelayCommand]
    private void ToggleQrTorch() => IsQrTorchOn = !IsQrTorchOn;

    /// <summary>
    /// Die drei Zoomstufen als normierte Werte. Bei der ueblichen Obergrenze
    /// von fuenffach entsprechen sie einfacher, zweifacher und dreifacher
    /// Vergroesserung; liegt die Obergrenze des Geraets darunter, sind die
    /// Beschriftungen entsprechend grosszuegig.
    /// </summary>
    private static readonly float[] QrZoomSteps = [0f, 0.25f, 0.5f];

    private static readonly string[] QrZoomLabels = ["1x", "2x", "3x"];

    private int _qrZoomStep;

    /// <summary>
    /// Schaltet die Vergroesserung in festen Stufen weiter. Ein Schieberegler
    /// waere im Kamerabild schwer zu treffen; drei Stufen reichen, um einen
    /// Ausweis hinter Glas oder am Lanyard heranzuholen.
    /// </summary>
    [RelayCommand]
    private void CycleQrZoom()
    {
        _qrZoomStep = (_qrZoomStep + 1) % QrZoomSteps.Length;
        QrZoomFactor = QrZoomSteps[_qrZoomStep];
        QrZoomText = QrZoomLabels[_qrZoomStep];
    }

    private void ResetQrZoom()
    {
        _qrZoomStep = 0;
        QrZoomFactor = QrZoomSteps[0];
        QrZoomText = QrZoomLabels[0];
    }

    [RelayCommand]
    private void OpenAppSettings()
    {
        try
        {
            AppInfo.Current.ShowSettingsUI();
        }
        catch (Exception ex)
        {
            QrStatusText = Texts.Format("Qr_SettingsFailedFormat", ex.Message);
        }
    }

    [RelayCommand]
    private Task ScanQrFromPhotoAsync() => ImportQrFromImageAsync(fromGallery: false);

    [RelayCommand]
    private Task ScanQrFromGalleryAsync() => ImportQrFromImageAsync(fromGallery: true);

    /// <summary>
    /// Rueckfalloption fuer Codes, die im Live-Bild nicht zu fassen sind. Das
    /// Standbild wird in voller Aufloesung und mit gruendlicher Suche
    /// ausgewertet, was deutlich mehr Zeit haben darf als ein Kamerabild.
    /// </summary>
    private async Task ImportQrFromImageAsync(bool fromGallery)
    {
        if (IsQrImageImportRunning || QrScanCompleted)
        {
            return;
        }

        IsQrImageImportRunning = true;
        IsQrScannerActive = false;
        string? importedPath = null;

        try
        {
            if (!fromGallery && !MediaPicker.Default.IsCaptureSupported)
            {
                QrStatusText = Texts.Get("Photo_NoCamera");
                return;
            }

            FileResult? photo;

            if (fromGallery)
            {
                var photos = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions
                {
                    Title = Texts.Get("Qr_PickImageTitle")
                });

                photo = photos?.FirstOrDefault();
            }
            else
            {
                photo = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions
                {
                    Title = Texts.Get("Qr_CaptureTitle")
                });
            }

            if (photo is null)
            {
                QrStatusText = Texts.Get("Qr_NoImageChosen");
                return;
            }

            QrStatusText = Texts.Get("Qr_SearchingImage");

            importedPath = await CopyToCacheAsync(photo);
            var codes = await _barcodeImageService.ReadBarcodesAsync(importedPath);
            var value = codes.FirstOrDefault();

            if (string.IsNullOrWhiteSpace(value))
            {
                QrStatusText = Texts.Get("Qr_NoCodeInImage");
                return;
            }

            await AcceptQrCodeAsync(value);
        }
        catch (Exception ex)
        {
            QrStatusText = Texts.Format("Qr_ImageFailedFormat", ex.Message);
        }
        finally
        {
            DeleteImportedImage(importedPath);
            IsQrImageImportRunning = false;

            if (!QrScanCompleted)
            {
                IsQrScannerActive = ShowQrScanStep && IsQrCameraAvailable && !IsQrPermissionDenied;
            }
        }
    }

    /// <summary>
    /// Legt eine unveraenderte Kopie im Cache ab. Die Bildoptimierung des
    /// Visitenkartenpfads waere hier schaedlich: ein dichter vCard-Code
    /// uebersteht das Herunterrechnen nicht.
    /// </summary>
    private static async Task<string> CopyToCacheAsync(FileResult photo)
    {
        var extension = Path.GetExtension(photo.FileName);
        if (string.IsNullOrWhiteSpace(extension))
        {
            extension = ".jpg";
        }

        var targetPath = Path.Combine(
            FileSystem.CacheDirectory,
            $"qr-import-{Guid.NewGuid():N}{extension}");

        await using var sourceStream = await photo.OpenReadAsync();
        await using var targetStream = File.Create(targetPath);
        await sourceStream.CopyToAsync(targetStream);

        return targetPath;
    }

    private static void DeleteImportedImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Die Kopie liegt im Cache und wird spaetestens vom System geraeumt.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// Der Treffer wechselt den Schritt. Ohne spuerbare Rueckmeldung ist am
    /// Stand nicht zu erkennen, ob der Scan gerade gegriffen hat.
    /// </summary>
    private static void SignalSuccessfulScan()
    {
        try
        {
            HapticFeedback.Default.Perform(HapticFeedbackType.Click);
        }
        catch (FeatureNotSupportedException)
        {
        }
        catch (Exception)
        {
            // Haptik ist eine Zugabe und darf den Scan nie scheitern lassen.
        }
    }

    private void TurnOffQrCameraAids()
    {
        IsQrTorchOn = false;
        IsQrThoroughSearchActive = false;
    }

    private void ResetQrScanState()
    {
        QrScanCompleted = false;
        QrScanSkipped = false;
        HasUnreadableQrContent = false;
        QrRawContent = string.Empty;
        QrStatusText = Texts.Get("Qr_PreparingCamera");
        ResetQrZoom();
        TurnOffQrCameraAids();
    }

    /// <summary>
    /// Ausstieg aus dem Scanschritt ohne Code - fuer Ausweise, die sich partout
    /// nicht lesen lassen, und fuer Geraete ohne Kamerafreigabe. Springt direkt
    /// zu den Kontaktdaten, damit die Pruefseite keinen Erfolg meldet, den es
    /// nicht gab.
    /// </summary>
    [RelayCommand]
    private async Task ContinueWithoutQrScanAsync()
    {
        QrScanSkipped = true;
        IsQrScannerActive = false;
        TurnOffQrCameraAids();

        await SaveAsync();
        await MoveStepAsync(1);
    }

    [RelayCommand]
    private void RestartQrScan()
    {
        ResetQrScanState();

        if (_steps.Count > 0 &&
            StepIndex > 0 &&
            _steps[StepIndex].Kind == LeadWizardStepKind.QrReview)
        {
            StepIndex--;
        }

        UpdateStep();
    }
}
