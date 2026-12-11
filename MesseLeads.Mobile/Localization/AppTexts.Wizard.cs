namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Erfassungsstrecke: Foto, Zuschnitt, Analyse, QR, Kontakt, Auswahl.</summary>
    private static readonly Dictionary<string, (string De, string En)> Wizard = new(StringComparer.Ordinal)
    {
        ["Wizard_Title"] = ("Lead erfassen", "Capture lead"),
        ["Wizard_Save"] = ("Lead speichern", "Save lead"),
        ["Wizard_StepProgressFormat"] = ("Schritt {0} von {1}", "Step {0} of {1}"),
        ["Wizard_MissingRequiredFieldsFormat"] = ("Bitte ausfüllen: {0}", "Please fill in: {0}"),
        ["Wizard_RequiredFieldsUnavailable"] = ("Die Pflichtfelder konnten noch nicht vom Server geladen werden. Stelle eine Verbindung zum Server her und versuche es erneut.", "The required fields could not be loaded from the server. Connect to the server and try again."),

        ["Step_PhotoTitle"] = ("Visitenkarte fotografieren", "Photograph business card"),
        ["Step_PhotoTitleGallery"] = ("Bild auswählen", "Choose an image"),
        ["Step_PhotoDescription"] = (
            "Nimm ein Foto der Visitenkarte auf.",
            "Take a photo of the business card."),
        ["Step_PhotoDescriptionGallery"] = (
            "Wähle ein vorhandenes Foto der Visitenkarte aus der Galerie.",
            "Choose an existing photo of the business card from your gallery."),
        ["Step_CropTitle"] = ("Foto zuschneiden", "Crop photo"),
        ["Step_CropDescription"] = (
            "Grenze das Foto auf die Visitenkarte und die relevanten Daten ein.",
            "Narrow the photo down to the business card and the relevant details."),
        ["Step_AnalyzeTitle"] = ("Visitenkarte analysieren", "Analyse business card"),
        ["Step_AnalyzeDescription"] = (
            "OCR und lokale KI lesen die Daten aus der Visitenkarte.",
            "OCR and on-device AI read the details from the business card."),
        ["Step_AnalysisTitle"] = ("Foto wird analysiert", "Analysing photo"),
        ["Step_AnalysisDescription"] = (
            "Das Visitenkartenfoto wird lokal ausgelesen und strukturiert.",
            "The business card photo is read and structured on this device."),
        ["Step_ContactCheckTitle"] = ("Kontaktdaten prüfen", "Check contact details"),
        ["Step_ContactCheckDescription"] = (
            "Prüfe Name, Firma, Telefon, E-Mail und Webseite.",
            "Check the name, company, phone, email and website."),
        ["Step_ContactTitle"] = ("Kontaktdaten", "Contact details"),
        ["Step_ContactDescriptionCorrect"] = (
            "Ergänze oder korrigiere die Kontaktdaten.",
            "Add or correct the contact details."),
        ["Step_ContactDescriptionCapture"] = (
            "Erfasse die wichtigsten Daten des Messekontakts.",
            "Capture the key details of this trade fair contact."),
        ["Step_AddressTitle"] = ("Adresse", "Address"),
        ["Step_AddressDescriptionCheck"] = (
            "Erfasse oder prüfe die Anschrift.",
            "Enter or check the postal address."),
        ["Step_AddressDescriptionOptional"] = (
            "Erfasse optional die Anschrift.",
            "Add the postal address if you like."),
        ["Step_QrScanTitle"] = ("QR-Code scannen", "Scan QR code"),
        ["Step_QrScanDescription"] = (
            "Scanne den QR-Code des Messekontakts.",
            "Scan this contact's QR code."),
        ["Step_QrReviewTitle"] = ("QR-Daten prüfen", "Check QR data"),
        ["Step_QrReviewDescription"] = (
            "Prüfe die aus dem QR-Code übernommenen Daten.",
            "Check the details taken from the QR code."),
        ["Step_SummaryTitle"] = ("Zusammenfassung", "Summary"),
        ["Step_SummaryDescription"] = (
            "Prüfe alles und speichere den Lead.",
            "Check everything and save the lead."),
        ["Step_LookupGroupsTitle"] = ("Auswahlbereiche", "Selection areas"),
        ["Step_LookupGroupsDescription"] = (
            "Die Auswahlbereiche sind noch nicht auf dem Gerät.",
            "The selection areas are not on this device yet."),

        ["Photo_Title"] = ("Visitenkarte", "Business card"),
        ["Photo_FileNotFound"] = (
            "Das Foto wurde lokal nicht gefunden.",
            "The photo was not found on this device."),
        ["Photo_DecodeFailed"] = (
            "Das Foto konnte nicht als Bild geladen werden.",
            "The photo could not be loaded as an image."),
        ["Photo_EncodeFailed"] = (
            "Das Foto konnte nicht als JPEG gespeichert werden.",
            "The photo could not be saved as JPEG."),
        ["Photo_CropSaveFailed"] = (
            "Das zugeschnittene Foto konnte nicht gespeichert werden.",
            "The cropped photo could not be saved."),
        ["Photo_ResizeFailed"] = (
            "Das Foto konnte nicht verkleinert werden.",
            "The photo could not be resized."),
        ["Photo_OpenCamera"] = ("📷  Kamera öffnen", "📷  Open camera"),
        ["Photo_ChooseFromGallery"] = ("🖼  Bild aus Galerie auswählen", "🖼  Choose image from gallery"),
        ["Photo_NoneTaken"] = ("Noch kein Foto aufgenommen.", "No photo taken yet."),
        ["Photo_PickTitle"] = ("Visitenkarte auswählen", "Choose business card"),
        ["Photo_CameraFailedFormat"] = (
            "Kamera konnte nicht geöffnet werden. Im Emulator ist häufig keine Kamera konfiguriert. " +
            "Teste alternativ auf einem echten Gerät oder aktiviere im Android Emulator die Webcam. " +
            "Details: {0}",
            "The camera could not be opened. Emulators often have no camera configured. " +
            "Try a real device instead, or switch the webcam on in the Android emulator. " +
            "Details: {0}"),
        ["Photo_CropFailed"] = (
            "Der gewählte Bildbereich konnte nicht erstellt werden.",
            "The selected image area could not be created."),
        ["Photo_JpegUnavailable"] = (
            "JPEG-Komprimierung ist auf diesem Gerät nicht verfügbar.",
            "JPEG compression is not available on this device."),
        ["Photo_CameraPermissionDenied"] = (
            "Kameraberechtigung wurde nicht erteilt.",
            "Camera permission was not granted."),
        ["Vision_NoImagePath"] = (
            "Es wurde kein Bildpfad übergeben.",
            "No image path was supplied."),
        ["Vision_PhotoNotFound"] = (
            "Das Visitenkartenfoto wurde nicht gefunden.",
            "The business card photo was not found."),
        ["Vision_PhotoNotReadable"] = (
            "Das Visitenkartenfoto konnte nicht geöffnet werden.",
            "The business card photo could not be opened."),
        ["Vision_AnalysisFailedFormat"] = (
            "Apple Vision konnte das Visitenkartenfoto nicht analysieren: {0}",
            "Apple Vision could not analyse the business card photo: {0}"),
        ["Photo_OpeningCamera"] = ("Kamera wird geöffnet...", "Opening camera..."),
        ["Photo_CaptureCancelled"] = ("Fotoaufnahme abgebrochen.", "Photo capture cancelled."),
        ["Photo_CameraErrorFormat"] = ("Kamera-Fehler: {0}", "Camera error: {0}"),
        ["Photo_PickCancelled"] = ("Bildauswahl abgebrochen.", "Image selection cancelled."),
        ["Photo_PickErrorFormat"] = ("Bildauswahl-Fehler: {0}", "Image selection error: {0}"),
        ["Photo_Preparing"] = ("Foto wird vorbereitet...", "Preparing photo..."),
        ["Photo_TakenCropOptional"] = (
            "Foto aufgenommen. Optional zuschneiden.",
            "Photo taken. Crop it if you like."),
        ["Photo_StoredCountFormat"] = (
            "{0} Foto(s) lokal gespeichert.",
            "{0} photo(s) stored on this device."),
        ["Photo_OpeningGallery"] = ("Bildauswahl wird geöffnet...", "Opening image picker..."),
        ["Photo_NoCamera"] = (
            "Dieses Gerät kann kein Foto aufnehmen.",
            "This device cannot take photos."),

        ["Photo_CaptureBack"] = ("Rückseite erfassen", "Capture the back"),
        ["Photo_RecaptureBack"] = ("Rückseite neu aufnehmen", "Retake the back"),
        ["Photo_BackTakenCropOptional"] = (
            "Rückseite aufgenommen. Optional zuschneiden.",
            "Back of the card taken. Crop it if you like."),
        ["Photo_BackStored"] = (
            "Rückseite gespeichert. Sie wird mit dem Lead übertragen, aber nicht ausgewertet – " +
            "die Angaben darauf stehen im Portal am Lead.",
            "Back of the card saved. It is transferred with the lead but not analysed – " +
            "you will find its details on the lead in the portal."),
        ["Photo_BackContactFilledFormat"] = (
            "Rückseite gespeichert. Aus dem Code darauf wurden {0} leere Feld(er) ergänzt – " +
            "bitte kurz prüfen.",
            "Back of the card saved. Its code filled {0} empty field(s) – please check them."),
        ["Photo_BackTextFilledFormat"] = (
            "Rückseite gespeichert. Von ihr wurden {0} leere Feld(er) ergänzt – " +
            "sie stammen teils aus gelesenem Text, bitte prüfen.",
            "Back of the card saved. It filled {0} empty field(s) – some come from " +
            "recognised text, please check them."),
        ["Photo_BackCodeNothingNew"] = (
            "Rückseite gespeichert. Der Code darauf enthält nichts, was hier noch gefehlt hätte.",
            "Back of the card saved. Its code holds nothing that was still missing here."),
        ["Photo_BackCancelled"] = (
            "Aufnahme der Rückseite abgebrochen.",
            "Capturing the back was cancelled."),
        ["Photo_BackErrorFormat"] = (
            "Die Rückseite konnte nicht erfasst werden: {0}",
            "The back of the card could not be captured: {0}"),

        ["Crop_Title"] = ("Foto zuschneiden", "Crop photo"),
        ["Crop_Hint"] = (
            "Verschiebe den roten Rahmen mit dem Finger und zieh ihn an den Ecken auf, " +
            "bis nur noch die Visitenkarte darin liegt.",
            "Drag the red frame with your finger and pull its corners until only the " +
            "business card is inside."),
        ["Crop_SelectionFormat"] = (
            "Ausschnitt: {0}% Breite, {1}% Höhe",
            "Crop: {0}% width, {1}% height"),
        ["Crop_UnknownSizeHint"] = (
            "Die Bildmaße konnten nicht gelesen werden – der Rahmen trifft den Ausschnitt deshalb nur " +
            "ungefähr. Nimm im Zweifel „Original analysieren“.",
            "The image dimensions could not be read – the frame therefore only roughly matches the crop. " +
            "If in doubt, choose “Analyse the original”."),
        ["Crop_Running"] = ("Foto wird zugeschnitten...", "Cropping photo..."),
        ["Crop_Done"] = ("Foto zugeschnitten.", "Photo cropped."),
        ["Crop_FailedFormat"] = ("Zuschneiden fehlgeschlagen: {0}", "Cropping failed: {0}"),
        ["Crop_UsingOriginal"] = ("Originalfoto wird verwendet.", "Using the original photo."),
        ["Crop_CardDetected"] = ("Kartenrand erkannt. Prüfe den Rahmen und passe ihn bei Bedarf an.", "Card edges detected. Check the frame and adjust it if needed."),
        ["Crop_Rotate"] = ("Foto drehen ↻", "Rotate photo ↻"),
        ["Crop_RotateHint"] = ("Dreht das Foto um 90 Grad im Uhrzeigersinn.", "Rotates the photo 90 degrees clockwise."),
        ["Crop_RotateFailedFormat"] = ("Das Foto konnte nicht gedreht werden: {0}", "The photo could not be rotated: {0}"),
        ["Crop_Apply"] = ("Zuschneiden und analysieren", "Crop and analyse"),
        ["Crop_UseOriginal"] = ("Original analysieren", "Analyse the original"),

        ["Crop_BackStepTitle"] = ("Rückseite zuschneiden", "Crop the back"),
        ["Crop_BackStepDescription"] = (
            "Grenze das Foto auf die Rückseite der Visitenkarte ein.",
            "Narrow the photo down to the back of the business card."),
        ["Crop_BackHint"] = (
            "Verschiebe den roten Rahmen mit dem Finger und zieh ihn an den Ecken auf, " +
            "bis nur noch die Rückseite der Visitenkarte darin liegt.",
            "Drag the red frame with your finger and pull its corners until only the " +
            "back of the business card is inside."),
        ["Crop_BackUnknownSizeHint"] = (
            "Die Bildmaße konnten nicht gelesen werden – der Rahmen trifft den Ausschnitt deshalb nur " +
            "ungefähr. Nimm im Zweifel „Original speichern“.",
            "The image dimensions could not be read – the frame therefore only roughly matches the crop. " +
            "If in doubt, choose “Save the original”."),
        ["Crop_BackReadingText"] = (
            "Die Rückseite wird ausgelesen...",
            "Reading the back of the card..."),
        ["Crop_ApplyBack"] = ("Zuschneiden und speichern", "Crop and save"),
        ["Crop_UseOriginalBack"] = ("Original speichern", "Save the original"),

        ["Analysis_Reading"] = ("Foto wird ausgelesen", "Reading photo"),
        ["Analysis_ReadingHint"] = (
            "Apple Vision erkennt den Text. Anschließend ordnet Qwen die Daten den Kontaktfeldern zu.",
            "Apple Vision reads the text. Qwen then maps the details to the contact fields."),
        ["Analysis_Heading"] = ("Analyse des Fotos", "Photo analysis"),
        ["Analysis_Idle"] = (
            "Die Analyse läuft gerade nicht. Du kannst sie wiederholen, den Ausschnitt ändern, " +
            "ein neues Foto aufnehmen oder mit den Kontaktdaten weitermachen.",
            "The analysis is not running. You can repeat it, change the crop, take a new photo " +
            "or carry on with the contact details."),
        ["Analysis_AutoForward"] = (
            "Du wirst automatisch zu den Kontaktdaten weitergeleitet.",
            "You will be taken to the contact details automatically."),
        ["Analysis_Repeat"] = ("Analyse wiederholen", "Repeat analysis"),
        ["Analysis_RecropPhoto"] = ("Foto neu zuschneiden", "Crop photo again"),
        ["Analysis_NewPhoto"] = ("Neues Foto aufnehmen", "Take a new photo"),
        ["Analysis_LocalTitle"] = ("Lokale Analyse", "On-device analysis"),
        ["Analysis_LocalHint"] = (
            "Das Foto wird lokal mit Apple Vision gelesen und anschließend durch Qwen über llama.cpp strukturiert.",
            "The photo is read on this device with Apple Vision and then structured by Qwen via llama.cpp."),
        ["Analysis_Run"] = ("Foto lokal analysieren", "Analyse photo on this device"),
        ["Analysis_OcrText"] = ("Erkannter OCR-Text", "Recognised OCR text"),
        ["Analysis_MapAgain"] = ("Felder erneut zuordnen", "Map fields again"),
        ["Analysis_Diagnostics"] = ("KI-Diagnose", "AI diagnostics"),
        ["Analysis_Runtime"] = ("Runtime", "Runtime"),
        ["Analysis_Model"] = ("Modell", "Model"),
        ["Analysis_Engine"] = ("Engine", "Engine"),
        ["Analysis_Timing"] = ("Timing", "Timing"),
        ["Analysis_QwenError"] = ("Qwen-/Runtime-Fehler", "Qwen / runtime error"),
        ["Analysis_QwenRaw"] = ("Qwen-Rohantwort", "Qwen raw response"),
        ["Analysis_ValidJson"] = ("Validiertes JSON", "Validated JSON"),
        ["Analysis_NotRunYet"] = ("KI noch nicht ausgeführt.", "AI has not run yet."),
        ["Analysis_RuntimeChecking"] = ("Runtime wird geprüft...", "Checking runtime..."),
        ["Analysis_ModelChecking"] = ("Modell wird geprüft...", "Checking model..."),
        ["Analysis_NoAnalysisYet"] = ("Noch keine Analyse ausgeführt.", "No analysis has run yet."),
        ["Analysis_NoTimingYet"] = ("Noch keine Zeitmessung vorhanden.", "No timing recorded yet."),
        ["Analysis_PhotoReading"] = ("Foto wird lokal gelesen...", "Reading photo on this device..."),
        ["Analysis_PhotoAnalysing"] = ("Foto wird analysiert...", "Analysing photo..."),
        ["Analysis_NoPhoto"] = ("Kein Visitenkartenfoto gefunden.", "No business card photo found."),
        ["Analysis_NoText"] = ("Kein Text erkannt.", "No text recognised."),
        ["Analysis_TextRecognised"] = (
            "Text erkannt. Felder werden vorgeschlagen...",
            "Text recognised. Suggesting fields..."),
        ["Analysis_DoneFormat"] = ("Analyse abgeschlossen ({0}).", "Analysis finished ({0})."),
        ["Analysis_PhotoDone"] = (
            "Foto analysiert. Kontaktdaten wurden übernommen.",
            "Photo analysed. The contact details have been filled in."),
        ["Analysis_ErrorFormat"] = ("Analyse-Fehler: {0}", "Analysis error: {0}"),
        ["Analysis_FieldsAppliedFormat"] = (
            "KI-Felder übernommen ({0}).",
            "AI fields applied ({0})."),
        ["Analysis_DiagnosticsErrorFormat"] = (
            "Diagnosefehler: {0}: {1}",
            "Diagnostics error: {0}: {1}"),
        ["Analysis_Running"] = ("Analyse läuft...", "Analysis running..."),
        ["Analysis_TimingRunning"] = ("Zeitmessung läuft...", "Timing in progress..."),
        ["Analysis_EngineFallbackFormat"] = ("{0} – Fallback aktiv", "{0} – fallback active"),
        ["Analysis_RuntimeAvailable"] = (
            "llama.cpp Runtime verfügbar",
            "llama.cpp runtime available"),
        ["Analysis_RuntimeUnavailable"] = (
            "llama.cpp Runtime nicht verfügbar",
            "llama.cpp runtime unavailable"),
        ["Analysis_RuntimeFallback"] = (
            "llama.cpp Runtime nicht verfügbar – Fallback auf lokale Regeln",
            "llama.cpp runtime unavailable – falling back to local rules"),
        ["Analysis_RuntimeUnavailableFormat"] = (
            "llama.cpp Runtime nicht verfügbar: {0}",
            "llama.cpp runtime unavailable: {0}"),
        ["Analysis_EngineNoInput"] = ("Keine Eingabe", "No input"),
        ["Analysis_NoOcrText"] = (
            "Es wurde kein OCR-Text übergeben.",
            "No OCR text was supplied."),
        ["Analysis_EngineLocalRules"] = (
            "Lokale Regeln (Runtime nicht verfügbar)",
            "Local rules (runtime unavailable)"),
        ["Analysis_EngineLocalRulesAfterAiError"] = (
            "Lokale Regeln (KI-Fehler)",
            "Local rules (AI error)"),
        ["Analysis_EngineLocalRulesAfterCancel"] = (
            "Lokale Regeln (KI abgebrochen)",
            "Local rules (AI stopped)"),
        ["Analysis_Cancel"] = ("Nicht warten", "Don't wait"),
        ["Analysis_CancelHint"] = (
            "Bricht das Sprachmodell ab. Die Felder füllen dann einfache Regeln – schneller, aber ungenauer.",
            "Stops the language model. Simple rules fill the fields instead – faster, but less accurate."),
        ["Analysis_Cancelling"] = ("Wird abgebrochen …", "Stopping …"),
        ["Analysis_EngineLocalRulesAfterTimeout"] = (
            "Lokale Regeln (KI zu langsam)",
            "Local rules (AI too slow)"),
        ["Analysis_AiErrorFormat"] = ("KI-Fehler: {0}", "AI error: {0}"),
        ["Analysis_RuntimeStatusUnknown"] = (
            "Runtime-Status konnte nicht ermittelt werden.",
            "The runtime status could not be determined."),
        ["Analysis_ModelStatusUnknown"] = (
            "Modellstatus konnte nicht ermittelt werden.",
            "The model status could not be determined."),
        ["Analysis_TimingOcrFormat"] = ("OCR: {0}", "OCR: {0}"),
        ["Analysis_TimingModelFormat"] = ("Modell: {0}", "Model: {0}"),
        ["Analysis_TimingInferenceFormat"] = ("Inferenz: {0}", "Inference: {0}"),
        ["Analysis_TimingJsonFormat"] = ("JSON: {0}", "JSON: {0}"),
        ["Analysis_TimingTotalFormat"] = ("KI gesamt: {0}", "AI total: {0}"),
        ["Analysis_TimingPromptFormat"] = ("Prompt: {0} Zeichen", "Prompt: {0} characters"),
        ["Analysis_NoTiming"] = ("Keine Zeitmessung vorhanden.", "No timing available."),
        ["Analysis_Preparing"] = ("Analyse wird vorbereitet...", "Preparing analysis..."),
        ["Analysis_StepTitleIdle"] = ("Foto-Analyse", "Photo analysis"),
        ["Analysis_StepDescriptionIdle"] = (
            "Die Analyse läuft gerade nicht.",
            "The analysis is not running."),
        ["Analysis_LocalAiRunning"] = (
            "Lokale KI analysiert Visitenkarte...",
            "On-device AI is analysing the business card..."),

        ["Qr_ScanTitle"] = ("QR-Code scannen", "Scan QR code"),
        ["Qr_CameraUnavailableTitle"] = ("Kamera nicht verfügbar", "Camera unavailable"),
        ["Qr_CameraUnavailableFormat"] = (
            "Der Kamerazugriff konnte nicht gestartet werden: {0}",
            "Camera access could not be started: {0}"),
        ["Qr_NoCameraAccess"] = ("Kein Kamerazugriff", "No camera access"),
        ["Qr_NoCameraAccessHint"] = (
            "Erlaube den Kamerazugriff in den Systemeinstellungen, dann startet der Scan beim nächsten Aufruf.",
            "Allow camera access in the system settings, then scanning starts the next time you open this step."),
        ["Qr_OpenSettings"] = ("Einstellungen öffnen", "Open settings"),
        ["Qr_Torch"] = ("Licht", "Light"),
        ["Qr_HoldSteady"] = (
            "QR-Code ruhig und formatfüllend vor die Kamera halten",
            "Hold the QR code steady and filling the frame"),
        ["Qr_UnknownFormat"] = ("Unbekanntes Codeformat", "Unknown code format"),
        ["Qr_UnknownFormatHint"] = (
            "Der Code wurde gelesen, enthält aber keine Kontaktdaten in bekannter Form. Das ist der Inhalt:",
            "The code was read but does not contain contact details in a known format. This is its content:"),
        ["Qr_ScanAgain"] = ("Anderen Code scannen", "Scan another code"),
        ["Qr_FallbackHint"] = (
            "Klappt der Scan nicht? Nimm den Code als Foto auf oder wähle ein vorhandenes Bild.",
            "Scan not working? Photograph the code or choose an existing image."),
        ["Qr_PhotographCode"] = ("Code fotografieren", "Photograph code"),
        ["Qr_ContinueWithout"] = ("Ohne Code fortfahren", "Continue without a code"),
        ["Qr_TapToFocus"] = (
            "Tippen stellt scharf. Die Verarbeitung erfolgt direkt auf dem Gerät.",
            "Tap to focus. Everything is processed on this device."),
        ["Qr_ReviewTitle"] = ("QR-Code erfolgreich gelesen", "QR code read successfully"),
        ["Qr_ReviewHint"] = (
            "Prüfe die übernommenen Daten. Im nächsten Schritt kannst du sie ändern.",
            "Check the details that were taken over. You can change them in the next step."),
        ["Qr_ScanAnother"] = ("Anderen QR-Code scannen", "Scan a different QR code"),
        ["Qr_PreparingCamera"] = ("Kamera wird vorbereitet...", "Preparing camera..."),
        ["Qr_Detected"] = (
            "QR-Code erkannt. Kontaktdaten werden übernommen...",
            "QR code detected. Taking over the contact details..."),
        ["Qr_NoKnownContactFormat"] = (
            "Der Code wurde gelesen, enthält aber kein bekanntes Kontaktformat.",
            "The code was read but does not contain a known contact format."),
        ["Qr_TakenOver"] = (
            "Kontaktdaten wurden erfolgreich übernommen.",
            "The contact details have been taken over."),
        ["Qr_FailedFormat"] = (
            "QR-Code konnte nicht verarbeitet werden: {0}",
            "The QR code could not be processed: {0}"),
        ["Qr_NoCameraOnDevice"] = (
            "Auf diesem Gerät steht keine Kamera für den Scan bereit.",
            "There is no camera available for scanning on this device."),
        ["Qr_PermissionNeeded"] = (
            "Für den QR-Scan wird der Kamerazugriff benötigt.",
            "Scanning QR codes requires camera access."),
        ["Qr_HoldSteadyStatus"] = (
            "Halte den QR-Code ruhig und formatfüllend vor die Kamera.",
            "Hold the QR code steady and filling the frame."),
        ["Qr_ThoroughSearch"] = (
            "Gründliche Suche läuft. Licht einschalten oder näher herangehen hilft jetzt.",
            "Searching thoroughly. Switching on the light or moving closer helps now."),
        ["Qr_SettingsFailedFormat"] = (
            "Die Einstellungen konnten nicht geöffnet werden: {0}",
            "The settings could not be opened: {0}"),
        ["Qr_PickImageTitle"] = ("Bild mit QR-Code auswählen", "Choose an image with a QR code"),
        ["Qr_CaptureTitle"] = ("QR-Code fotografieren", "Photograph QR code"),
        ["Qr_NoImageChosen"] = ("Es wurde kein Bild ausgewählt.", "No image was chosen."),
        ["Qr_SearchingImage"] = (
            "Das Bild wird nach einem Code durchsucht...",
            "Searching the image for a code..."),
        ["Qr_NoCodeInImage"] = (
            "Auf dem Bild war kein lesbarer Code. Näher heran und den Code formatfüllend aufnehmen.",
            "There was no readable code in the image. Move closer and fill the frame with the code."),
        ["Qr_ImageFailedFormat"] = (
            "Das Bild konnte nicht gelesen werden: {0}",
            "The image could not be read: {0}"),

        ["Contact_Title"] = ("Kontaktdaten", "Contact details"),
        ["Contact_SalutationPlaceholder"] = ("Anrede wählen", "Select salutation"),
        ["FieldSource_Manual"] = ("von Hand", "typed in"),
        ["FieldSource_Code"] = ("aus Code", "from code"),
        ["FieldSource_CardText"] = ("von der Karte gelesen", "read from card"),
        ["FieldSource_BackText"] = ("von der Rückseite gelesen", "read from back"),
        ["Conflict_Title"] = ("Abweichende Angaben", "Different details"),
        ["Conflict_Hint"] = ("Die Erkennung hat andere Werte gefunden, als eingetragen sind. Tippe an, welcher bleiben soll. Bis dahin bleibt der eingetragene.", "Recognition found values that differ from the ones entered. Tap the one to keep. Until then, the entered value stays."),
        ["Conflict_Current"] = ("Bisher", "Current"),
        ["Conflict_IncomingFormat"] = ("Neu · {0}", "New · {0}"),
        ["Conflict_KeepA11yFormat"] = ("{0}: bisherigen Wert {1} behalten", "{0}: keep current value {1}"),
        ["Conflict_TakeA11yFormat"] = ("{0}: neuen Wert {1} übernehmen", "{0}: use new value {1}"),
        ["Conflict_KeepAll"] = ("Alle behalten", "Keep all"),
        ["Conflict_TakeAll"] = ("Alle neuen übernehmen", "Use all new"),
        ["Contact_SalutationSuggested"] = ("Aus dem Vornamen vorgeschlagen – bitte prüfen.", "Suggested from the first name – please check."),
        ["Contact_FirstNamePlaceholder"] = ("Vorname eingeben", "Enter first name"),
        ["Contact_LastNamePlaceholder"] = ("Nachname eingeben", "Enter last name"),
        ["Contact_CompanyPlaceholder"] = ("Firma eingeben", "Enter company"),
        ["Contact_JobTitlePlaceholder"] = ("Position eingeben", "Enter job title"),
        ["Contact_EmailPlaceholder"] = ("E-Mail-Adresse eingeben", "Enter email address"),
        ["Contact_PhonePlaceholder"] = ("Telefonnummer eingeben", "Enter phone number"),
        ["Contact_MobilePlaceholder"] = ("Mobilnummer eingeben", "Enter mobile number"),
        ["Contact_WebsitePlaceholder"] = ("Webseite eingeben", "Enter website"),
        ["Contact_StreetPlaceholder"] = ("Straße und Hausnummer eingeben", "Enter street and number"),
        ["Contact_PostalCodePlaceholder"] = ("Postleitzahl eingeben", "Enter postal code"),
        ["Contact_CityPlaceholder"] = ("Ort eingeben", "Enter city"),
        ["Contact_CountryPlaceholder"] = ("Land eingeben", "Enter country"),

        ["Lookup_SyncMasterData"] = ("Stammdaten synchronisieren", "Synchronise master data"),
        ["Lookup_MissingHint"] = (
            "Es sind noch keine Stammdaten auf dem Gerät. Lade sie jetzt herunter, um diese Auswahl zu füllen.",
            "There is no master data on this device yet. Download it now to fill this selection."),
        ["Lookup_NoneFromServer"] = (
            "Es wurden keine Stammdaten vom Server geliefert.",
            "The server did not return any master data."),
        ["Lookup_DownloadFailedFormat"] = (
            "Stammdaten konnten nicht geladen werden: {0}",
            "Master data could not be loaded: {0}"),
        ["Lookup_SingleSelectionHint"] = (
            "Bitte höchstens einen Eintrag wählen.",
            "Please choose at most one entry."),
        ["Lookup_GroupRequiredHint"] = (
            "In diesem Bereich muss eine Auswahl getroffen werden.",
            "A choice has to be made in this area."),
        // Ohne Einzelauswahl kann der Bereich Textfelder und Entweder-oder
        // tragen - gefordert ist eine Angabe, nicht zwingend eine Auswahl.
        ["Lookup_GroupRequiredAnyHint"] = (
            "In diesem Bereich muss mindestens eine Angabe gemacht werden.",
            "At least one entry has to be filled in this area."),

        ["Lookup_FollowUpNote"] = ("Notiz zur Folgeaktion", "Note on the follow-up"),
        ["Lookup_FollowUpAppointment"] = ("Folgetermin", "Follow-up appointment"),
        ["Lookup_FollowUpStartDate"] = ("Startdatum", "Start date"),
        ["Lookup_FollowUpStartTime"] = ("Startzeit", "Start time"),
        ["Lookup_FollowUpEnd"] = ("Ende", "End"),
        ["Lookup_FollowUpDuration"] = ("Dauer (Minuten)", "Duration (minutes)"),
        // Hinweise, keine Forderungen: Der Folgetermin ist freiwillig. Sie sagen
        // nur, warum noch kein Termin gespeichert wird.
        ["Lookup_FollowUpAppointmentIncomplete"] = (
            "Ohne Startdatum und Startzeit wird kein Folgetermin gespeichert.",
            "Without a start date and time no follow-up appointment is saved."),
        ["Lookup_FollowUpDurationIncomplete"] = (
            "Ohne Dauer in ganzen Minuten wird kein Folgetermin gespeichert.",
            "Without a duration in whole minutes no follow-up appointment is saved."),
        ["Lookup_FollowUpSameDayHint"] = (
            "Der Folgetermin muss am selben Tag enden – sonst wird er nicht gespeichert. " +
            "Passe die Startzeit oder die Dauer an.",
            "The follow-up appointment has to end on the same day, otherwise it is not saved. " +
            "Adjust the start time or the duration."),

        ["Check_EmailFormat"] = (
            "Das sieht nicht nach einer E-Mail-Adresse aus.",
            "This doesn't look like an email address."),
        ["Check_PhoneFormat"] = (
            "Bitte die Nummer prüfen: nur Ziffern, Leerzeichen und + ( ) - / erwartet, mindestens 6 Ziffern.",
            "Check the number: only digits, spaces and + ( ) - / expected, at least 6 digits."),
        ["Check_ZipCodeFormat"] = (
            "Die Postleitzahl passt nicht zum Land.",
            "The postcode doesn't match the country."),
        ["Check_DuplicateEmailFormat"] = (
            "Diese E-Mail-Adresse gibt es schon: {0}, erfasst am {1:d}.",
            "This email address already exists: {0}, captured on {1:d}."),
        ["Check_DuplicateNameFormat"] = (
            "Name und Firma gibt es schon: {0}, erfasst am {1:d}.",
            "This name and company already exist: {0}, captured on {1:d}."),
        ["Check_DuplicateOpen"] = ("Vorhandenen öffnen", "Open existing"),
        ["Check_DuplicateIgnore"] = ("Trotzdem neu anlegen", "Create new anyway"),
        ["Check_DuplicateOpenTitle"] = ("Vorhandenen Lead öffnen?", "Open the existing lead?"),
        ["Check_DuplicateOpenDiscards"] = (
            "Der neue Entwurf wird verworfen, samt Fotos.",
            "The new draft and its photos will be discarded."),
        ["Check_DuplicateOpenKeeps"] = (
            "Deine Änderungen an diesem Lead werden vorher gespeichert.",
            "Your changes to this lead are saved first."),
        ["Summary_Title"] = ("Zusammenfassung", "Summary"),
        ["Summary_SectionContact"] = ("Kontakt", "Contact"),
        ["Summary_SectionAddress"] = ("Adresse", "Address"),
        ["Summary_CityLine"] = ("PLZ und Ort", "Postcode and city"),
        ["Summary_FollowUpAppointment"] = ("Termin", "Appointment"),
        ["Summary_AppointmentValueFormat"] = ("{0:ddd, d.M.yyyy}, {0:HH:mm}–{1:HH:mm} Uhr", "{0:ddd, d MMM yyyy}, {0:HH:mm}–{1:HH:mm}"),
        ["Summary_Empty"] = ("Keine Angaben", "Nothing entered"),
        ["Summary_Edit"] = ("Bearbeiten", "Edit"),
        ["Summary_Photos"] = ("Visitenkarte", "Business card"),
        ["Summary_Front"] = ("Vorderseite", "Front"),
        ["Summary_Back"] = ("Rückseite", "Back"),
        ["Summary_Hint"] = (
            "Prüfe die Angaben. Mit „Lead speichern“ wird der Lead lokal gespeichert und später synchronisiert.",
            "Check the details. “Save lead” stores the lead on this device and synchronises it later.")
    };
}
