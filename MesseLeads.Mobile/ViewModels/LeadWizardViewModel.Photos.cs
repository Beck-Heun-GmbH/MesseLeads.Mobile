using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Fotos der Karte: Aufnahme, Zuschnitt, Rueckseite.
/// </summary>
public partial class LeadWizardViewModel
{
    [RelayCommand]
    private async Task TakeBusinessCardPhotoAsync()
    {
        if (Lead is null)
            return;

        try
        {
            // Diese beiden Befehle nehmen immer die Vorderseite auf. Ohne das
            // Zuruecksetzen koennte eine abgebrochene Rueckseitenaufnahme den
            // Zuschnitt danach auf das falsche Bild ansetzen.
            ResetCaptureToBusinessCardFront();

            ImageStatusText = Texts.Get("Photo_OpeningCamera");
            ShowAutomaticBusinessCardAnalysisStep(
                aiStatusText: Texts.Get("Photo_OpeningCamera"),
                imageStatusText: Texts.Get("Photo_OpeningCamera"));

            var image = await _imageService.AddBusinessCardPhotoAsync(Lead.LocalId);

            if (image is null)
            {
                MoveToBusinessCardPhotoStep();
                ImageStatusText = Texts.Get("Photo_CaptureCancelled");
                return;
            }

            // Wie bei der Rueckseite: Eine neue Aufnahme ersetzt die vorige.
            // Sonst gingen alle Versuche hoch und im Portal hingen mehrere
            // Vorderseiten derselben Karte am Lead.
            await _imageService.DeleteOtherPendingAsync(
                Lead.LocalId,
                LocalLeadImageService.BusinessCardImageType,
                image.LocalImageId);

            await MoveToCropImageStepAsync(image);
        }
        catch (Exception ex)
        {
            ImageStatusText = Texts.Format("Photo_CameraErrorFormat", ex.Message);
        }
    }

    [RelayCommand]
    private async Task PickBusinessCardPhotoAsync()
    {
        if (Lead is null)
            return;

        try
        {
            ResetCaptureToBusinessCardFront();

            ImageStatusText = Texts.Get("Photo_OpeningGallery");
            ShowAutomaticBusinessCardAnalysisStep(
                aiStatusText: Texts.Get("Photo_OpeningGallery"),
                imageStatusText: Texts.Get("Photo_OpeningGallery"));

            var image = await _imageService.PickBusinessCardPhotoAsync(Lead.LocalId);

            if (image is null)
            {
                MoveToBusinessCardPhotoStep();
                ImageStatusText = Texts.Get("Photo_PickCancelled");
                return;
            }

            // Wie bei der Rueckseite: Eine neue Aufnahme ersetzt die vorige.
            // Sonst gingen alle Versuche hoch und im Portal hingen mehrere
            // Vorderseiten derselben Karte am Lead.
            await _imageService.DeleteOtherPendingAsync(
                Lead.LocalId,
                LocalLeadImageService.BusinessCardImageType,
                image.LocalImageId);

            await MoveToCropImageStepAsync(image);
        }
        catch (Exception ex)
        {
            ImageStatusText = Texts.Format("Photo_PickErrorFormat", ex.Message);
        }
    }

    private bool IsCapturingBusinessCardBack =>
        _captureImageType == LocalLeadImageService.BusinessCardBackImageType;

    private void ResetCaptureToBusinessCardFront()
    {
        _captureImageType = LocalLeadImageService.BusinessCardImageType;
        _backCaptureReturnIndex = -1;
        _backCardContact = null;
    }

    /// <summary>
    /// Nimmt die Rueckseite der Visitenkarte auf.
    /// </summary>
    /// <remarks>
    /// Das Bild wird gesichert, zugeschnitten und mit dem Lead uebertragen.
    /// Ein QR- oder Barcode darauf - oder ersatzweise der gelesene Text - fuellt
    /// nur Felder, die noch leer sind; was schon dasteht, bleibt unangetastet.
    ///
    /// Die Quelle richtet sich nach dem Startmodus: Wer ueber die Galerie
    /// eingestiegen ist, hat auf diesem Geraet in der Regel keine brauchbare
    /// Kamera zur Hand.
    /// </remarks>
    [RelayCommand]
    private async Task TakeBusinessCardBackPhotoAsync()
    {
        if (Lead is null)
        {
            return;
        }

        var fromGallery = _startMode == LeadStartMode.Gallery;

        try
        {
            _captureImageType = LocalLeadImageService.BusinessCardBackImageType;
            _backCaptureReturnIndex = StepIndex;
            _backCardContact = null;
            BusinessCardBackStatusText = "";
            ImageStatusText = Texts.Get(fromGallery ? "Photo_OpeningGallery" : "Photo_OpeningCamera");

            var image = fromGallery
                ? await _imageService.PickBusinessCardPhotoAsync(Lead.LocalId, _captureImageType)
                : await _imageService.AddBusinessCardPhotoAsync(Lead.LocalId, _captureImageType);

            if (image is null)
            {
                await ReturnFromBackCaptureAsync(Texts.Get("Photo_BackCancelled"));
                return;
            }

            // Eine erneute Aufnahme ersetzt die vorige, statt eine zweite
            // Rueckseite an den Lead zu haengen.
            await _imageService.DeleteOtherPendingAsync(
                Lead.LocalId,
                _captureImageType,
                image.LocalImageId);

            _backCardContact = await ReadContactFromCodeAsync(image.LocalFilePath);

            await MoveToCropImageStepAsync(image);
        }
        catch (Exception ex)
        {
            await ReturnFromBackCaptureAsync(Texts.Format("Photo_BackErrorFormat", ex.Message));
        }
    }

    /// <summary>
    /// Sucht auf der Rueckseite einen Code mit Kontaktdaten.
    /// </summary>
    /// <remarks>
    /// Sehr viele Karten tragen den QR-Code hinten, und ein vCard-Code liefert
    /// strukturierte Felder statt geratener OCR-Zeilen. Gelesen wird das
    /// gespeicherte Bild vor dem Zuschnitt: Es zeigt die ganze Karte, der
    /// Zuschnitt kann den Code nur noch wegschneiden.
    ///
    /// Haeufig stehen zwei Codes nebeneinander, etwa einer mit den
    /// Kontaktdaten und einer mit einem Link. Genommen wird nicht der erste
    /// deutbare, sondern der inhaltsreichste: Ein blosser Link wird als
    /// Webseite gedeutet und gilt damit bereits als Kontakt - er wuerde die
    /// vCard daneben verdraengen, wenn der Dekoder ihn zuerst findet.
    ///
    /// Findet sich nichts, bleibt es dabei: Das Foto ist gespeichert, und
    /// gescheiterte Codesuche ist kein Fehler, den der Benutzer sehen muesste.
    /// </remarks>
    private async Task<QrContactData?> ReadContactFromCodeAsync(string imagePath)
    {
        if (!_barcodeImageService.IsSupported || string.IsNullOrWhiteSpace(imagePath))
        {
            return null;
        }

        try
        {
            var codes = await _barcodeImageService.ReadBarcodesAsync(imagePath);

            return codes
                .Select(_vCardParserService.Parse)
                .Where(contact => contact.HasContactData)
                .OrderByDescending(CountContactFields)
                .FirstOrDefault();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static int CountContactFields(QrContactData contact) =>
        ContactFields.From(contact).CountFilled();

    /// <summary>
    /// Ist ueberhaupt noch etwas zu gewinnen?
    /// </summary>
    /// <remarks>
    /// Der Textlauf kostet Sekunden auf dem Geraet. Steht alles schon da,
    /// waere er verschenkte Wartezeit am Messestand. Das Land bleibt
    /// aussen vor, es ist vorbelegt.
    /// </remarks>
    private bool HasEmptyContactField() => ReadContactFields().HasEmptyFieldBesidesCountry();

    /// <summary>
    /// Liest den Text der Rueckseite und fuellt damit, was noch leer ist.
    /// </summary>
    /// <remarks>
    /// Derselbe Weg wie bei der Vorderseite - OCR, dann das Sprachmodell -
    /// nur mit der Prompt-Fassung fuer Rueckseiten und auf dem zugeschnittenen
    /// Bild, das der Benutzer gerade festgelegt hat.
    ///
    /// Die Diagnosewerte bleiben unberuehrt: Sie gehoeren im Admin-Schritt zur
    /// Vorderseite, und ein Lauf ueber die Rueckseite wuerde dort stillschweigend
    /// andere Zahlen hinterlassen.
    ///
    /// Scheitert etwas, bleibt es dabei. Die Rueckseite ist eine Zugabe; ihr
    /// Fehlschlag darf die Aufnahme nicht zu einem Fehler machen.
    /// </remarks>
    private async Task<int> FillEmptyFieldsFromBackTextAsync()
    {
        if (Lead is null)
        {
            return 0;
        }

        var image = await _imageService.GetLatestBusinessCardImageAsync(
            Lead.LocalId,
            LocalLeadImageService.BusinessCardBackImageType);

        if (image is null ||
            string.IsNullOrWhiteSpace(image.LocalFilePath) ||
            !File.Exists(image.LocalFilePath))
        {
            return 0;
        }

        try
        {
            var rawText = await _visionService.ReadBusinessCardAsync(image.LocalFilePath);

            if (string.IsNullOrWhiteSpace(rawText))
            {
                return 0;
            }

            using var reading = BeginBusinessCardReading();

            try
            {
                var backResult = await _localAiService.ReadBusinessCardAsync(
                    rawText,
                    BusinessCardSide.Back,
                    reading.Token);

                // Nur in leere Felder: Die Rueckseite ist die unsicherere Quelle.
                return MergeContactFields(ContactFields.From(backResult), ContactMergeMode.FillEmpty, ContactFieldSource.BackText);
            }
            finally
            {
                EndBusinessCardReading(reading);
            }
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>
    /// Beendet die Rueckseitenaufnahme und setzt den Benutzer auf den Schritt
    /// zurueck, von dem aus er sie angestossen hat.
    /// </summary>
    private async Task ReturnFromBackCaptureAsync(string statusText)
    {
        var returnIndex = _backCaptureReturnIndex;

        ResetCaptureToBusinessCardFront();
        BusinessCardBackStatusText = statusText;

        await LoadImagesAsync(updateStatusText: false);

        if (returnIndex >= 0 && returnIndex < _steps.Count)
        {
            StepIndex = returnIndex;
        }

        UpdateStep();
    }

    [RelayCommand]
    private async Task CropBusinessCardImageAsync()
    {
        // Waehrend die Rueckseite ausgelesen wird, steht der Benutzer weiter
        // vor diesem Schritt. Ein zweiter Tipper wuerde denselben Lauf noch
        // einmal anstossen.
        if (Lead is null || IsReadingBusinessCardBack)
        {
            return;
        }

        try
        {
            IsBusy = true;
            CropStatusText = Texts.Get("Crop_Running");

            var image = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId, _captureImageType);
            if (image is null)
            {
                CropStatusText = Texts.Get("Analysis_NoPhoto");
                return;
            }

            await _imageService.CropAsync(image, CropLeft, CropTop, CropRight, CropBottom);
            CropStatusText = Texts.Get("Crop_Done");
            await ContinueWithCapturedImageAsync();
        }
        catch (Exception ex)
        {
            CropStatusText = Texts.Format("Crop_FailedFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
            UpdateStep();
        }
    }

    [RelayCommand]
    private async Task UseOriginalBusinessCardImageAsync()
    {
        if (IsReadingBusinessCardBack)
        {
            return;
        }

        CropStatusText = Texts.Get("Crop_UsingOriginal");
        await ContinueWithCapturedImageAsync();
    }

    private async Task MoveToCropImageStepAsync(LocalLeadImage image)
    {
        await LoadImagesAsync(updateStatusText: false);
        ResetCropSelection();

        await LoadCropImageAsync(image);
        await ApplyDetectedCardBoundsAsync(image.LocalFilePath);
        ImageStatusText = Texts.Get(IsCapturingBusinessCardBack
            ? "Photo_BackTakenCropOptional"
            : "Photo_TakenCropOptional");

        var cropIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.CropImage);
        if (cropIndex < 0)
        {
            await ContinueWithCapturedImageAsync();
            return;
        }

        StepIndex = cropIndex;
        UpdateStep();
    }

    private async Task LoadCropImageAsync(LocalLeadImage image)
    {
        CropImagePath = image.LocalFilePath;
        CropImageAspectRatio = await LocalLeadImageService.GetAspectRatioAsync(image.LocalFilePath) ?? 0d;

        // Ohne Seitenverhaeltnis kann die Ansicht ihre Auswahlflaeche nicht auf
        // das Foto legen; der Ausschnitt liegt dann daneben. Das soll der
        // Benutzer sehen und nicht als schlechtes Zuschneiden erleben.
        CropStatusText = Texts.Get((CropImageAspectRatio > 0d, IsCapturingBusinessCardBack) switch
        {
            (true, false) => "Crop_Hint",
            (true, true) => "Crop_BackHint",
            (false, false) => "Crop_UnknownSizeHint",
            (false, true) => "Crop_BackUnknownSizeHint"
        });
    }

    /// <summary>
    /// Stellt sicher, dass der Zuschnittschritt ein Foto zeigt.
    /// </summary>
    /// <remarks>
    /// Der Schritt wird nicht mehr nur direkt nach der Aufnahme erreicht,
    /// sondern auch beim Zurueckgehen aus den Kontaktdaten. Ohne geladenes Bild
    /// waere er dann genauso leer wie zuvor die Analyseanzeige.
    /// </remarks>
    private async Task EnsureCropImageLoadedAsync()
    {
        if (Lead is null)
        {
            return;
        }

        var image = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId, _captureImageType);

        // Gegen den Pfad pruefen und nicht nur gegen "irgendein Bild geladen":
        // Nach einer Rueckseitenaufnahme steht hier noch deren Datei. Die ist
        // vorhanden und lesbar - nur eben die falsche Seite.
        if (image is not null &&
            string.Equals(CropImagePath, image.LocalFilePath, StringComparison.Ordinal) &&
            File.Exists(CropImagePath))
        {
            return;
        }

        if (image is null ||
            string.IsNullOrWhiteSpace(image.LocalFilePath) ||
            !File.Exists(image.LocalFilePath))
        {
            // Ohne Foto gibt es nichts zuzuschneiden. Dann gehoert der Benutzer
            // auf die Aufnahme und nicht vor einen leeren Rahmen.
            CropImagePath = "";
            CropImageAspectRatio = 0d;
            MoveToBusinessCardPhotoStep();
            return;
        }

        ResetCropSelection();
        await LoadCropImageAsync(image);
        await ApplyDetectedCardBoundsAsync(image.LocalFilePath);
    }

    /// <summary>
    /// Legt den Rahmen auf die erkannte Karte, wenn eine zu sehen ist.
    /// </summary>
    /// <remarks>
    /// Der Benutzer sieht den Vorschlag und kann ihn verschieben wie bisher.
    /// Ohne Treffer bleibt der gewohnte Rahmen; daran aendert sich nichts.
    /// </remarks>
    private async Task ApplyDetectedCardBoundsAsync(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || CropImageAspectRatio <= 0d)
        {
            return;
        }

        var bounds = await _cardBoundsDetector.DetectAsync(imagePath);

        // Waehrend der Erkennung kann der Benutzer schon weiter sein oder ein
        // anderes Foto gewaehlt haben.
        if (bounds is not { } found ||
            !string.Equals(CropImagePath, imagePath, StringComparison.Ordinal))
        {
            return;
        }

        CropLeft = found.Left;
        CropTop = found.Top;
        CropRight = found.Right;
        CropBottom = found.Bottom;
        UpdateCropSelectionText();
        CropStatusText = Texts.Get("Crop_CardDetected");
    }

    /// <summary>
    /// Dreht das Foto um eine Vierteldrehung, fuer Karten, die quer zum
    /// Telefon fotografiert wurden. Die Texterkennung liest nur aufrechte
    /// Zeilen zuverlaessig.
    /// </summary>
    [RelayCommand]
    private async Task RotateBusinessCardImageAsync()
    {
        if (Lead is null || IsBusy || IsReadingBusinessCardBack)
        {
            return;
        }

        try
        {
            IsBusy = true;

            var image = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId, _captureImageType);
            if (image is null)
            {
                CropStatusText = Texts.Get("Analysis_NoPhoto");
                return;
            }

            await _imageService.RotateClockwiseAsync(image);
            await LoadImagesAsync(updateStatusText: false);

            ResetCropSelection();
            await LoadCropImageAsync(image);
            await ApplyDetectedCardBoundsAsync(image.LocalFilePath);
        }
        catch (Exception ex)
        {
            CropStatusText = Texts.Format("Crop_RotateFailedFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
            UpdateStep();
        }
    }

    /// <summary>
    /// Bringt den Benutzer vom Analyseschritt zurueck auf den Zuschnitt.
    /// </summary>
    [RelayCommand]
    private async Task GoToCropImageStepAsync()
    {
        var cropIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.CropImage);

        if (cropIndex < 0)
        {
            MoveToBusinessCardPhotoStep();
            return;
        }

        StepIndex = cropIndex;
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }

    /// <summary>
    /// Verwirft das aktuelle Foto nicht, startet aber die Aufnahme erneut.
    /// </summary>
    [RelayCommand]
    private void GoToBusinessCardPhotoStep()
    {
        MoveToBusinessCardPhotoStep();
    }

    /// <summary>
    /// Fuehrt nach dem Zuschnitt weiter - je nach Kartenseite in die Analyse
    /// oder zurueck zum Ausgangsschritt.
    /// </summary>
    private async Task ContinueWithCapturedImageAsync()
    {
        if (IsCapturingBusinessCardBack)
        {
            await ReturnFromBackCaptureAsync(await TakeOverBackCardDataAsync());
            return;
        }

        await ContinueWithBusinessCardImageAsync();
    }

    /// <summary>
    /// Uebernimmt, was die Rueckseite hergab, und formuliert die Rueckmeldung
    /// dazu.
    /// </summary>
    /// <remarks>
    /// Zwei Quellen in fester Reihenfolge: zuerst ein Code, dann der gelesene
    /// Text. Der Code liefert strukturierte Felder, der Text geratene - was
    /// der Code schon gefuellt hat, soll der Text nicht anfassen. Der Textlauf
    /// faellt ganz aus, wenn ohnehin nichts mehr fehlt.
    ///
    /// Der Benutzer muss vier Faelle auseinanderhalten koennen: nichts
    /// gefunden, etwas gefunden das nichts Neues brachte, aus dem Code
    /// ergaenzt und von der Rueckseite gelesen. "Gespeichert" allein liesse ihn
    /// im zweiten Fall vergeblich nach den Angaben suchen, und ein gelesener
    /// Wert verdient einen anderen Blick als ein Wert aus einem Code.
    /// </remarks>
    private async Task<string> TakeOverBackCardDataAsync()
    {
        var fromCode = _backCardContact is { } contact
            ? MergeContactFields(ContactFields.From(contact), ContactMergeMode.FillEmpty, ContactFieldSource.Code)
            : 0;

        var fromText = 0;

        if (HasEmptyContactField())
        {
            try
            {
                IsReadingBusinessCardBack = true;
                CropStatusText = Texts.Get("Crop_BackReadingText");
                fromText = await FillEmptyFieldsFromBackTextAsync();
            }
            finally
            {
                IsReadingBusinessCardBack = false;
            }
        }

        if (fromCode + fromText == 0)
        {
            return Texts.Get(_backCardContact is null
                ? "Photo_BackStored"
                : "Photo_BackCodeNothingNew");
        }

        await SaveAsync();

        return fromText > 0
            ? Texts.Format("Photo_BackTextFilledFormat", fromCode + fromText)
            : Texts.Format("Photo_BackContactFilledFormat", fromCode);
    }

    private async Task ContinueWithBusinessCardImageAsync()
    {
        ImageStatusText = Texts.Get("Photo_Preparing");
        ShowAutomaticBusinessCardAnalysisStep();
        await LoadImagesAsync(updateStatusText: false);
        ImageStatusText = Texts.Get("Analysis_PhotoAnalysing");
        await AnalyzeBusinessCardPhotoCoreAsync(advanceAfterSuccess: true);
    }

    private void ResetCropSelection()
    {
        CropLeft = 0.05d;
        CropTop = 0.12d;
        CropRight = 0.95d;
        CropBottom = 0.88d;
        UpdateCropSelectionText();
    }

    private void UpdateCropSelectionText()
    {
        var width = Math.Max(0d, CropRight - CropLeft);
        var height = Math.Max(0d, CropBottom - CropTop);
        CropSelectionText = Texts.Format(
            "Crop_SelectionFormat", width.ToString("P0"), height.ToString("P0"));
    }

    private void ShowAutomaticBusinessCardAnalysisStep(
        string? aiStatusText = null,
        string? imageStatusText = null)
    {
        if (IsAdmin)
        {
            return;
        }

        // Nicht als Vorgabewert der Parameter: der muesste eine Konstante
        // sein und bliebe damit in einer Sprache stehen.
        aiStatusText ??= Texts.Get("Analysis_Preparing");
        imageStatusText ??= Texts.Get("Analysis_PhotoAnalysing");

        var analysisIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.BusinessCardAnalysis);
        if (analysisIndex < 0)
        {
            return;
        }

        StepIndex = analysisIndex;
        AiStatusText = aiStatusText;
        ImageStatusText = imageStatusText;
        UpdateStep();
    }

    private void MoveToBusinessCardPhotoStep()
    {
        var photoIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.BusinessCardPhoto);
        if (photoIndex < 0)
        {
            return;
        }

        StepIndex = photoIndex;
        UpdateStep();
    }

    private async Task LoadImagesAsync(bool updateStatusText = true)
    {
        if (Lead is null)
        {
            HasBusinessCardImage = false;
            HasBusinessCardBackImage = false;
            if (updateStatusText)
            {
                ImageStatusText = Texts.Get("Photo_NoneTaken");
            }
            return;
        }

        var images = await _imageService.GetForLeadAsync(Lead.LocalId);
        var businessCardImages = images
            .Where(x => x.ImageType == LocalLeadImageService.BusinessCardImageType)
            .ToList();

        HasBusinessCardImage = businessCardImages.Any();
        HasBusinessCardBackImage = images.Any(
            x => x.ImageType == LocalLeadImageService.BusinessCardBackImageType);

        if (updateStatusText)
        {
            ImageStatusText = HasBusinessCardImage
                ? Texts.Format("Photo_StoredCountFormat", businessCardImages.Count)
                : Texts.Get("Photo_NoneTaken");
        }
    }
}
