using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

public partial class LeadWizardViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly LocalLeadService _localLeadService;
    private readonly LookupSyncService _lookupSyncService;
    private readonly LocalLeadImageService _imageService;
    private readonly ILocalAiService _localAiService;
    private readonly ILocalVisionService _visionService;
    private readonly LeadSyncService _leadSyncService;
    private readonly VCardParserService _vCardParserService;
    private readonly IBarcodeImageService _barcodeImageService;
    private readonly ICardBoundsDetector _cardBoundsDetector;
    private readonly LocalAiDiagnosticsService _aiDiagnosticsService;
    private readonly AuthSessionService _authSessionService;

    private const string FollowUpGroupKey = "FollowUp";

    /// <summary>
    /// Vorbelegung des Landes. Bewusst nicht uebersetzt: das Land ist erfasste
    /// Information und geht so an den Server. Uebersetzt stuenden im CRM zwei
    /// Schreibweisen desselben Landes nebeneinander.
    /// </summary>
    private const string DefaultCountry = "Deutschland";

    private Guid? _localLeadId;
    private LeadStartMode _startMode = LeadStartMode.Photo;
    private readonly List<LeadWizardStep> _steps = [];
    private readonly Dictionary<string, ObservableCollection<SelectableLookupItem>> _itemsByGroup = [];
    private List<LocalLookupGroup> _lookupGroups = [];
    private bool _hasLoaded;
    private bool _lookupItemsLoaded;
    private string? _savedSignature;
    private bool _aiDiagnosticsLoaded;
    private bool _openedExistingLead;
    private bool _initialPhotoSourceStarted;

    /// <summary>
    /// Welche Seite der Visitenkarte gerade durch Aufnahme und Zuschnitt
    /// laeuft.
    /// </summary>
    /// <remarks>
    /// Aufnahme, Zuschnitt und Rueckkehr sind fuer beide Seiten dieselben
    /// Schritte. Nur daran haengt, welches Bild sie anfassen und ob am Ende
    /// die Analyse laeuft.
    /// </remarks>
    private string _captureImageType = LocalLeadImageService.BusinessCardImageType;

    /// <summary>
    /// Schritt, auf den die Rueckseitenaufnahme zurueckkehrt; -1, wenn gerade
    /// keine laeuft.
    /// </summary>
    private int _backCaptureReturnIndex = -1;

    /// <summary>
    /// Kontaktdaten aus einem Code auf der zuletzt aufgenommenen Rueckseite.
    /// </summary>
    /// <remarks>
    /// Gelesen wird direkt nach der Aufnahme, uebernommen erst bei der
    /// Rueckkehr: Dazwischen liegt der Zuschnitt, und wer ihn abbricht, soll
    /// keine halb uebernommenen Felder vorfinden.
    /// </remarks>
    private QrContactData? _backCardContact;

    public bool IsFinishing { get; private set; }

    [ObservableProperty] private int stepIndex;
    [ObservableProperty] private LeadWizardStepKind? currentStepKind;
    [ObservableProperty] private string stepTitle = "";
    [ObservableProperty] private string progressText = "";
    [ObservableProperty] private string leadTitle = "";

    [ObservableProperty] private LeadRequiredFields? requiredFields;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequiredFieldsError))]
    private string? requiredFieldsError;

    /// <summary>
    /// Pflichtfelder, die beim letzten Prüfen leer waren. Daran hängt der rote
    /// Rahmen am Feld selbst; der Text unten nennt dieselben noch einmal.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<string> missingRequiredFields = [];

    public bool HasRequiredFieldsError => !string.IsNullOrEmpty(RequiredFieldsError);

    // Ein neuer Schritt beginnt ohne Beanstandung: Der rote Rahmen gehört zu
    // dem Versuch weiterzublättern, der ihn ausgelöst hat.
    partial void OnCurrentStepKindChanged(LeadWizardStepKind? value) => ClearRequiredFieldsNotice();

    private void ClearRequiredFieldsNotice()
    {
        RequiredFieldsError = null;
        MissingRequiredFields = [];

        foreach (var item in _itemsByGroup.Values.SelectMany(x => x))
        {
            item.HasRequiredError = false;
        }
    }

    /// <summary>
    /// Nimmt die Beanstandung von einem Feld, sobald etwas darin steht.
    /// </summary>
    /// <remarks>
    /// Der rote Rahmen gehört zu dem Versuch weiterzublättern, der ihn
    /// ausgelöst hat. Wer daraufhin tippt, hat ihn erledigt und soll das sofort
    /// sehen - nicht erst beim nächsten "Weiter". Beanstandet bleibt dabei nur,
    /// was schon beanstandet war: Ein Feld, das der Benutzer gerade erst leert,
    /// wird hier nicht rot.
    /// </remarks>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        UpdateFieldChecks(e.PropertyName);
        TrackManualFieldEdit(e.PropertyName);

        if (e.PropertyName == nameof(HighlightedFields))
        {
            OnPropertyChanged(nameof(IsSalutationHighlighted));
        }

        if (MissingRequiredFields.Count == 0 ||
            e.PropertyName is null or nameof(MissingRequiredFields) or nameof(RequiredFieldsError) ||
            RequiredFields is not { } fields ||
            Lead is not { } lead)
        {
            return;
        }

        ApplyEditsToLead(lead);

        var stillMissing = fields.FindMissing(lead);
        var remaining = MissingRequiredFields.Where(stillMissing.Contains).ToArray();

        if (remaining.Length == MissingRequiredFields.Count)
        {
            return;
        }

        MissingRequiredFields = remaining;
        RequiredFieldsError = remaining.Length == 0
            ? null
            : LeadRequiredFields.FormatMissing(Texts.Language, remaining);
    }

    [ObservableProperty] private bool showBusinessCardStep;
    [ObservableProperty] private bool showCropImageStep;
    [ObservableProperty] private bool showBusinessCardAnalysisStep;

    /// <summary>
    /// Wahr, wenn der Analyseschritt sichtbar ist, aber gerade nichts analysiert wird.
    /// </summary>
    /// <remarks>
    /// Der Schritt zeigt sonst nur einen Fortschritt ohne Bedienelemente. Steht die
    /// Analyse still, braucht der Benutzer dort Auswege statt eines toten Bildschirms.
    /// </remarks>
    [ObservableProperty] private bool isBusinessCardAnalysisIdle;
    [ObservableProperty] private bool showOcrStep;
    [ObservableProperty] private bool showContactStep;
    [ObservableProperty] private bool showAddressStep;
    [ObservableProperty] private bool showSummaryStep;
    [ObservableProperty] private bool showQrScanStep;
    [ObservableProperty] private bool showQrReviewStep;
    [ObservableProperty] private string stepDescription = "";

    [ObservableProperty] private bool canGoPrevious;
    [ObservableProperty] private bool canGoNext = true;
    [ObservableProperty] private bool canFinish;
    [ObservableProperty] private bool isAdmin;
    [ObservableProperty] private bool isAnalyzingBusinessCard;
    [ObservableProperty] private bool showCameraPhotoAction = true;
    [ObservableProperty] private bool showGalleryPhotoAction = true;
    [ObservableProperty] private bool showLookupDownloadPrompt;
    [ObservableProperty] private bool isDownloadingLookups;
    [ObservableProperty] private string lookupDownloadText = "";
    [ObservableProperty] private string tradeFairHeaderText = "FoxyLeads";

    [ObservableProperty] private string? salutation;
    [ObservableProperty] private string? firstName;
    [ObservableProperty] private string? lastName;
    [ObservableProperty] private string? company;
    [ObservableProperty] private string? jobTitle;
    [ObservableProperty] private string? email;
    [ObservableProperty] private string? phone;
    [ObservableProperty] private string? mobile;
    [ObservableProperty] private string? website;

    /// <summary>Auswahlwerte fuer die Anrede, feste Liste wie am Server.</summary>
    public IReadOnlyList<string> SalutationOptions { get; } = Salutations.All;

    public string SalutationMale => Salutations.Male;

    public string SalutationFemale => Salutations.Female;

    public string SalutationDiverse => Salutations.Diverse;

    [ObservableProperty] private string? street;
    [ObservableProperty] private string? zipCode;
    [ObservableProperty] private string? city;
    [ObservableProperty] private string? country;

    [ObservableProperty] private string? visitDay;
    [ObservableProperty] private bool wantsNewsletter;
    [ObservableProperty] private string? followUpNotes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FollowUpAppointmentEnd), nameof(HasFollowUpAppointment))]
    [NotifyPropertyChangedFor(nameof(ShowFollowUpAppointmentHint), nameof(FollowUpAppointmentHint))]
    private DateTime? followUpDate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FollowUpAppointmentEnd), nameof(HasFollowUpAppointment))]
    [NotifyPropertyChangedFor(nameof(ShowFollowUpAppointmentHint), nameof(FollowUpAppointmentHint))]
    private TimeSpan? followUpTime;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FollowUpAppointmentEnd), nameof(HasFollowUpAppointment))]
    [NotifyPropertyChangedFor(nameof(ShowFollowUpAppointmentHint), nameof(FollowUpAppointmentHint))]
    private string? followUpDurationInput = LocalLead.DefaultFollowUpDurationMinutes.ToString();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFollowUpAppointmentHint), nameof(FollowUpAppointmentHint))]
    private bool showFollowUpAppointment;

    private int FollowUpDurationMinutes => int.TryParse(FollowUpDurationInput, out var minutes) && minutes > 0
        ? minutes
        : 0;
    private DateTime? FollowUpAppointmentStart => LocalLead.CreateFollowUpAppointment(FollowUpDate, FollowUpTime);
    public DateTime? FollowUpAppointmentEnd => LocalLead.CalculateFollowUpAppointmentEnd(
        FollowUpAppointmentStart, FollowUpDurationMinutes);

    public bool HasFollowUpAppointment => FollowUpAppointmentEnd.HasValue;

    /// <summary>
    /// Hinweis, solange der Folgetermin unvollstaendig ist.
    /// </summary>
    /// <remarks>
    /// Der Termin haelt niemanden mehr auf. Gespeichert wird er aber nur
    /// vollstaendig, und was unbemerkt verschwindet, meldet der Benutzer
    /// spaeter als verlorene Eingabe. Der Hinweis sagt, was noch fehlt - er
    /// fordert nichts.
    /// </remarks>
    public bool ShowFollowUpAppointmentHint => ShowFollowUpAppointment && !HasFollowUpAppointment;

    public string FollowUpAppointmentHint => Texts.Get((FollowUpAppointmentStart, FollowUpDurationMinutes) switch
    {
        (null, _) => "Lookup_FollowUpAppointmentIncomplete",
        (_, 0) => "Lookup_FollowUpDurationIncomplete",
        _ => "Lookup_FollowUpSameDayHint"
    });

    [ObservableProperty]
    private string imageStatusText = "";

    [ObservableProperty]
    private bool hasBusinessCardImage;

    [ObservableProperty]
    private bool hasBusinessCardBackImage;

    /// <summary>
    /// Steuert die Schaltflaeche fuer die Rueckseite im Kontakt- und im
    /// Analyseschritt.
    /// </summary>
    /// <remarks>
    /// Beide Schritte gibt es auch ohne Visitenkarte - im manuellen Weg und
    /// nach einem QR-Scan. Dort gibt es keine Rueckseite zu fotografieren.
    /// </remarks>
    [ObservableProperty]
    private bool showBusinessCardBackAction;

    [ObservableProperty]
    private string businessCardBackActionText = "";

    /// <summary>
    /// Rueckmeldung nach der Rueckseitenaufnahme, sichtbar im Kontaktschritt.
    /// </summary>
    /// <remarks>
    /// Der Benutzer kehrt in ein Formular zurueck, das genauso aussieht wie
    /// vorher. Ohne diesen Satz bliebe offen, ob die Aufnahme angekommen ist.
    /// </remarks>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBusinessCardBackStatus))]
    private string businessCardBackStatusText = "";

    public bool HasBusinessCardBackStatus => !string.IsNullOrWhiteSpace(BusinessCardBackStatusText);

    [ObservableProperty]
    private string cropImagePath = "";

    /// <summary>
    /// Breite geteilt durch Hoehe des Zuschnittfotos, 0 wenn unbekannt.
    /// </summary>
    /// <remarks>
    /// Die Zuschnittansicht legt ihre Auswahlflaeche damit genau auf das
    /// dargestellte Bild. Ohne das rechnet der Rahmen in Koordinaten des
    /// Containers samt schwarzer Balken, der Zuschnitt aber in Koordinaten des
    /// Bildes - und der Benutzer schneidet etwas anderes, als er sieht.
    /// </remarks>
    [ObservableProperty]
    private double cropImageAspectRatio;

    [ObservableProperty]
    private string cropStatusText = "";

    /// <summary>
    /// Der Text der Rueckseite wird gerade ausgelesen.
    /// </summary>
    /// <remarks>
    /// OCR und Sprachmodell brauchen Sekunden, und der Benutzer steht
    /// solange vor dem Zuschnittschritt. Ohne sichtbares Zeichen haelt er die
    /// App fuer haengen geblieben und tippt die Schaltflaeche erneut an.
    /// </remarks>
    [ObservableProperty]
    private bool isReadingBusinessCardBack;

    /// <summary>
    /// Beschriftung der Zuschnitt-Schaltflaechen.
    /// </summary>
    /// <remarks>
    /// Nicht fest im XAML: Die Rueckseite wird nur gespeichert, nicht
    /// analysiert. "Zuschneiden und analysieren" waere dort schlicht unwahr.
    /// </remarks>
    [ObservableProperty]
    private string cropApplyText = "";

    [ObservableProperty]
    private string cropUseOriginalText = "";

    [ObservableProperty]
    private string cropSelectionText = "";

    [ObservableProperty]
    private double cropLeft = 0.05d;

    [ObservableProperty]
    private double cropTop = 0.12d;

    [ObservableProperty]
    private double cropRight = 0.95d;

    [ObservableProperty]
    private double cropBottom = 0.88d;

    [ObservableProperty]
    private ObservableCollection<SelectableLookupItem> currentLookupItems = [];

    [ObservableProperty]
    private bool currentGroupIsSingleSelection;

    /// <summary>
    /// Im angezeigten Bereich muss etwas angegeben sein.
    /// </summary>
    /// <remarks>
    /// Die Pflicht am Bereich gilt unabhaengig von der Einzelauswahl: dort
    /// fordert sie einen gewaehlten Eintrag, sonst irgendeinen Eintrag mit
    /// Wert. Was einzelne Eintraege fuer sich fordern, steht an ihnen.
    /// </remarks>
    [ObservableProperty]
    private bool currentGroupIsRequired;

    /// <summary>
    /// Der Hinweis zur Pflicht am Bereich, passend zu seiner Art.
    /// </summary>
    [ObservableProperty]
    private string currentGroupRequiredHint = "";

    [ObservableProperty]
    private bool showFollowUpNotes;

    [ObservableProperty]
    private string aiStatusText = "";

    [ObservableProperty]
    private string ocrRawText = "";

    [ObservableProperty]
    private string aiRuntimeStatus = "";

    [ObservableProperty]
    private string aiModelStatus = "";

    [ObservableProperty]
    private string aiModelPath = "";

    [ObservableProperty]
    private string aiEngineText = "";

    [ObservableProperty]
    private string aiTimingText = "";

    [ObservableProperty]
    private string aiRawResponse = "";

    [ObservableProperty]
    private string aiParsedJson = "";

    [ObservableProperty]
    private string aiErrorText = "";

    [ObservableProperty]
    private bool hasAiError;

    [ObservableProperty]
    private bool hasAiRawResponse;

    [ObservableProperty]
    private bool hasAiParsedJson;

    [ObservableProperty]
    private string qrStatusText = "";

    [ObservableProperty]
    private string qrRawContent = "";

    [ObservableProperty]
    private bool isQrScannerActive;

    [ObservableProperty]
    private bool qrScanCompleted;

    /// <summary>Taschenlampe. Am Stand ist das Licht selten auf der Seite des Scanners.</summary>
    [ObservableProperty]
    private bool isQrTorchOn;

    /// <summary>Falsch auf Geraeten ohne Kameraleuchte - praktisch jedem iPad.</summary>
    [ObservableProperty]
    private bool canUseQrTorch;

    /// <summary>
    /// Vergroesserung der Kamera, <b>normiert von 0 bis 1</b> - kein Faktor.
    /// ZXing rechnet den Wert selbst auf den Bereich zwischen einfacher und
    /// maximaler Vergroesserung des Geraets um (hoechstens fuenffach). Ein hier
    /// eingetragenes "1f" hiesse deshalb nicht "einfach", sondern Anschlag.
    /// </summary>
    [ObservableProperty]
    private float qrZoomFactor;

    [ObservableProperty]
    private string qrZoomText = "1x";

    /// <summary>Falsch, wenn das Geraet gar keine nutzbare Kamera hat.</summary>
    [ObservableProperty]
    private bool isQrCameraAvailable = true;

    /// <summary>Steuert den Hinweis samt Sprung in die Systemeinstellungen.</summary>
    [ObservableProperty]
    private bool isQrPermissionDenied;

    [ObservableProperty]
    private bool canImportQrFromImage;

    [ObservableProperty]
    private bool isQrImageImportRunning;

    /// <summary>
    /// Wahr, sobald der Scanner von der schnellen auf die gruendliche Suche
    /// umgeschaltet hat.
    /// </summary>
    [ObservableProperty]
    private bool isQrThoroughSearchActive;

    /// <summary>
    /// Wahr, wenn ein Code gelesen wurde, aber kein bekanntes Kontaktformat
    /// enthielt. Dann ist der Rohinhalt alles, was von dem Scan bleibt.
    /// </summary>
    [ObservableProperty]
    private bool hasUnreadableQrContent;

    /// <summary>
    /// Wahr, wenn der Benutzer den Scanschritt bewusst ohne Code verlassen hat.
    /// </summary>
    [ObservableProperty]
    private bool qrScanSkipped;

    public LocalLead? Lead { get; private set; }

    public LeadWizardViewModel(
        INavigationService navigationService,
        LocalLeadService localLeadService,
        LookupSyncService lookupSyncService,
        LocalLeadImageService imageService,
        ILocalAiService localAiService,
        ILocalVisionService visionService,
        LeadSyncService leadSyncService,
        VCardParserService vCardParserService,
        IBarcodeImageService barcodeImageService,
        LocalAiDiagnosticsService aiDiagnosticsService,
        AuthSessionService authSessionService,
        ICardBoundsDetector cardBoundsDetector)
    {
        _cardBoundsDetector = cardBoundsDetector;
        _navigationService = navigationService;
        _localLeadService = localLeadService;
        _lookupSyncService = lookupSyncService;
        _imageService = imageService;
        _localAiService = localAiService;
        _visionService = visionService;

        LeadTitle = Texts.Get("Lead_Unnamed");
        LookupDownloadText = Texts.Get("Lookup_MissingHint");
        Country = DefaultCountry;
        ImageStatusText = Texts.Get("Photo_NoneTaken");
        CropStatusText = Texts.Get("Crop_Hint");
        CropApplyText = Texts.Get("Crop_Apply");
        CropUseOriginalText = Texts.Get("Crop_UseOriginal");
        BusinessCardBackActionText = Texts.Get("Photo_CaptureBack");
        AiStatusText = Texts.Get("Analysis_NotRunYet");
        AiRuntimeStatus = Texts.Get("Analysis_RuntimeChecking");
        AiModelStatus = Texts.Get("Analysis_ModelChecking");
        AiEngineText = Texts.Get("Analysis_NoAnalysisYet");
        AiTimingText = Texts.Get("Analysis_NoTimingYet");
        QrStatusText = Texts.Get("Qr_PreparingCamera");
        TradeFairHeaderText = Texts.Get("App_Name");

        Title = Texts.Get("Wizard_Title");
        UpdateStep();
        _leadSyncService = leadSyncService;
        _vCardParserService = vCardParserService;
        _barcodeImageService = barcodeImageService;
        _aiDiagnosticsService = aiDiagnosticsService;
        _authSessionService = authSessionService;

        CanImportQrFromImage = barcodeImageService.IsSupported;
        CanUseQrTorch = CameraCapabilities.HasTorch;
    }

    partial void OnCropLeftChanged(double value)
    {
        CropLeft = Math.Clamp(value, 0d, CropRight - 0.05d);
        UpdateCropSelectionText();
    }

    partial void OnCropTopChanged(double value)
    {
        CropTop = Math.Clamp(value, 0d, CropBottom - 0.05d);
        UpdateCropSelectionText();
    }

    partial void OnCropRightChanged(double value)
    {
        CropRight = Math.Clamp(value, CropLeft + 0.05d, 1d);
        UpdateCropSelectionText();
    }

    partial void OnCropBottomChanged(double value)
    {
        CropBottom = Math.Clamp(value, CropTop + 0.05d, 1d);
        UpdateCropSelectionText();
    }

    public void SetLeadId(Guid localLeadId)
    {
        _localLeadId = localLeadId;
        _openedExistingLead = true;
    }

    public void SetStartMode(LeadStartMode startMode)
    {
        _startMode = startMode;
        _initialPhotoSourceStarted = false;
        BuildSteps();
        StepIndex = 0;
        UpdateStep();
    }

    private void BuildSteps()
    {
        _steps.Clear();

        switch (_startMode)
        {
            case LeadStartMode.Photo:
            case LeadStartMode.Gallery:
                var startsWithGallery = _startMode == LeadStartMode.Gallery;

                _steps.Add(new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.BusinessCardPhoto,
                    Title = Texts.Get(startsWithGallery
                        ? "Step_PhotoTitleGallery"
                        : "Step_PhotoTitle"),
                    Description = Texts.Get(startsWithGallery
                        ? "Step_PhotoDescriptionGallery"
                        : "Step_PhotoDescription")
                });

                _steps.Add(new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.CropImage,
                    Title = Texts.Get("Step_CropTitle"),
                    Description = Texts.Get("Step_CropDescription")
                });

                if (IsAdmin)
                {
                    _steps.Add(new LeadWizardStep
                    {
                        Kind = LeadWizardStepKind.AnalyzeImage,
                        Title = Texts.Get("Step_AnalyzeTitle"),
                        Description = Texts.Get("Step_AnalyzeDescription")
                    });
                }
                else
                {
                    _steps.Add(new LeadWizardStep
                    {
                        Kind = LeadWizardStepKind.BusinessCardAnalysis,
                        Title = Texts.Get("Step_AnalysisTitle"),
                        Description = Texts.Get("Step_AnalysisDescription")
                    });
                }

                _steps.AddRange([
                    new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.Contact,
                    Title = Texts.Get("Step_ContactCheckTitle"),
                    Description = Texts.Get("Step_ContactCheckDescription")
                },
                new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.Address,
                    Title = Texts.Get("Step_AddressTitle"),
                    Description = Texts.Get("Step_AddressDescriptionCheck")
                }
                ]);
                break;

            case LeadStartMode.Qr:
                _steps.AddRange([
                    new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.QrScan,
                    Title = Texts.Get("Step_QrScanTitle"),
                    Description = Texts.Get("Step_QrScanDescription")
                },
                new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.QrReview,
                    Title = Texts.Get("Step_QrReviewTitle"),
                    Description = Texts.Get("Step_QrReviewDescription")
                },
                new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.Contact,
                    Title = Texts.Get("Step_ContactTitle"),
                    Description = Texts.Get("Step_ContactDescriptionCorrect")
                },
                new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.Address,
                    Title = Texts.Get("Step_AddressTitle"),
                    Description = Texts.Get("Step_AddressDescriptionCheck")
                }
                ]);
                break;

            case LeadStartMode.Manual:
                _steps.AddRange([
                    new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.Contact,
                    Title = Texts.Get("Step_ContactTitle"),
                    Description = Texts.Get("Step_ContactDescriptionCapture")
                },
                new LeadWizardStep
                {
                    Kind = LeadWizardStepKind.Address,
                    Title = Texts.Get("Step_AddressTitle"),
                    Description = Texts.Get("Step_AddressDescriptionOptional")
                }
                ]);
                break;
        }

        AddLookupGroupSteps();

        _steps.Add(new LeadWizardStep
        {
            Kind = LeadWizardStepKind.Summary,
            Title = Texts.Get("Step_SummaryTitle"),
            Description = Texts.Get("Step_SummaryDescription")
        });
    }

    private void AddLookupGroupSteps()
    {
        if (_lookupGroups.Count == 0)
        {
            _steps.Add(new LeadWizardStep
            {
                Kind = LeadWizardStepKind.LookupGroup,
                Title = Texts.Get("Step_LookupGroupsTitle"),
                Description = Texts.Get("Step_LookupGroupsDescription")
            });

            return;
        }

        foreach (var group in _lookupGroups)
        {
            _steps.Add(new LeadWizardStep
            {
                Kind = LeadWizardStepKind.LookupGroup,
                Title = Texts.Localize(group.Label, group.LabelEn),
                Description = Texts.Localize(group.Description, group.DescriptionEn),
                GroupKey = group.Key
            });
        }
    }

    private void RebuildStepsPreservingPosition()
    {
        var current = StepIndex >= 0 && StepIndex < _steps.Count
            ? _steps[StepIndex]
            : null;

        BuildSteps();

        var index = current is null
            ? -1
            : _steps.FindIndex(x => x.Kind == current.Kind && x.GroupKey == current.GroupKey);

        if (index < 0)
        {
            index = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.LookupGroup);
        }

        StepIndex = Math.Max(index, 0);
        UpdateStep();
    }

    public async Task LoadAsync()
    {
        if (_hasLoaded)
        {
            UpdateStep();
            await EnsureCurrentStepDataLoadedAsync();
            return;
        }

        if (_localLeadId is null)
        {
            Lead = await _localLeadService.CreateDraftAsync();
            _localLeadId = Lead.LocalId;
        }
        else
        {
            Lead = await _localLeadService.GetAsync(_localLeadId.Value);
        }

        if (Lead is null)
        {
            Lead = await _localLeadService.CreateDraftAsync();
            _localLeadId = Lead.LocalId;
        }

        // Lead ist ab hier garantiert gesetzt. Ueber die await-Aufrufe hinweg
        // kann der Compiler das fuer eine Property nicht nachvollziehen, daher
        // die lokale Kopie der Referenz.
        var lead = Lead;

        IsAdmin = await _authSessionService.IsAdminAsync();
        _lookupGroups = await _lookupSyncService.GetGroupsAsync(lead.TradeFairKey);
        BuildSteps();

        LoadFromLead();
        _savedSignature = BuildLeadSignature(lead);
        await RefreshRequiredFieldsAsync();
        await LoadImagesAsync();

        _hasLoaded = true;
        UpdateLeadTitle();
        MovePastCompletedBusinessCardFlowForExistingLead();
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }

    public async Task StartInitialPhotoSourceIfNeededAsync()
    {
        if (_initialPhotoSourceStarted || _openedExistingLead || Lead is null)
        {
            return;
        }

        if (_startMode == LeadStartMode.Photo)
        {
            _initialPhotoSourceStarted = true;
            await TakeBusinessCardPhotoAsync();
            return;
        }

        if (_startMode == LeadStartMode.Gallery)
        {
            _initialPhotoSourceStarted = true;
            await PickBusinessCardPhotoAsync();
        }
    }

    /// <summary>
    /// Schreibt die eingetippten Werte in den Lead - ohne ihn zu speichern.
    /// </summary>
    /// <remarks>
    /// Getrennt von <see cref="SaveAsync"/>, weil die Pflichtfeldprüfung
    /// während des Tippens denselben Stand braucht: Sie liest den Lead, nicht
    /// die Eingabefelder, und sähe sonst immer den Stand von vorhin.
    /// </remarks>
    private void ApplyEditsToLead(LocalLead lead)
    {
        lead.Gender = Salutation;
        ReadContactFields().ApplyTo(lead);
        lead.FieldSourcesJson = _fieldSources.Serialize();

        lead.VisitDay = VisitDay;
        lead.WantsNewsletter = WantsNewsletter;
        lead.FollowUpNotes = FollowUpNotes;
    }

    public async Task SaveAsync()
    {
        if (Lead is null)
        {
            return;
        }

        ApplyEditsToLead(Lead);

        if (_lookupItemsLoaded)
        {
            Lead.SelectionsJson = BuildSelectionsJson();
            if (_itemsByGroup.TryGetValue(FollowUpGroupKey, out var items) && items.Count > 0 &&
                !items.Any(IsFollowUpSelected))
            {
                FollowUpDate = null;
                FollowUpTime = null;
                FollowUpDurationInput = LocalLead.DefaultFollowUpDurationMinutes.ToString();
            }
        }

        Lead.FollowUpDate = FollowUpDate?.Date;
        Lead.FollowUpTime = FollowUpTime;
        var durationMinutes = FollowUpDurationMinutes;
        Lead.FollowUpDurationMinutes = durationMinutes == LocalLead.DefaultFollowUpDurationMinutes
            ? null
            : durationMinutes;
        var signature = BuildLeadSignature(Lead);

        if (_savedSignature == signature)
        {
            UpdateLeadTitle();
            return;
        }

        await _localLeadService.SaveAsync(Lead);
        _savedSignature = signature;
        UpdateLeadTitle();
    }

    private static string BuildLeadSignature(LocalLead lead)
    {
        return string.Join("~|~",
            lead.Gender, lead.FirstName, lead.LastName, lead.Company, lead.JobTitle,
            lead.Email, lead.Phone, lead.Mobile, lead.Website,
            lead.Street, lead.ZipCode, lead.City, lead.Country,
            lead.VisitDay, lead.WantsNewsletter, lead.FollowUpNotes,
            lead.FollowUpDate?.Ticks, lead.FollowUpTime?.Ticks, lead.FollowUpDurationMinutes,
            lead.SelectionsJson);
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        if (CurrentStepKind is not { } step)
        {
            return;
        }

        if (step is LeadWizardStepKind.Contact or LeadWizardStepKind.Address)
        {
            await RefreshRequiredFieldsAsync();
            if (CurrentStepKind != step)
            {
                return;
            }
        }

        await SaveAsync();
        if (Lead is { } lead && RequiredFields?.FindMissing(lead, step) is { Count: > 0 } missing)
        {
            RequiredFieldsError = LeadRequiredFields.FormatMissing(Texts.Language, missing);
            MissingRequiredFields = missing;
            return;
        }

        if (step == LeadWizardStepKind.LookupGroup &&
            FindMissingLookupEntries(_steps[StepIndex].GroupKey) is { Count: > 0 } missingEntries)
        {
            RequiredFieldsError = FormatMissingLookupEntries(missingEntries);
            return;
        }

        ClearRequiredFieldsNotice();

        await MoveStepAsync(1);
    }

    private async Task RefreshRequiredFieldsAsync()
    {
        var fields = Connectivity.Current.NetworkAccess == NetworkAccess.None
            ? null
            : await _lookupSyncService.TryRefreshRequiredLeadFieldsAsync();

        RequiredFields = fields ?? _lookupSyncService.GetCachedRequiredLeadFields();
    }

    [RelayCommand]
    private async Task PreviousAsync()
    {
        await SaveAsync();
        await MoveStepAsync(-1);
    }

    /// <summary>
    /// Geht einen Schritt vor oder zurueck und ueberspringt dabei reine
    /// Fortschrittsschritte.
    /// </summary>
    /// <remarks>
    /// Der Analyseschritt zeigt nur, wie weit die Auswertung ist, und hat selbst
    /// keine Bedienelemente. Wer aus den Kontaktdaten zurueckging, landete auf
    /// dieser stehenden Anzeige und kam weder vor noch zurueck. Zurueck gehoert
    /// deshalb auf den Zuschnitt, wo sich Ausschnitt, Analyse und neues Foto
    /// erneut anstossen lassen.
    /// </remarks>
    private async Task MoveStepAsync(int direction)
    {
        // Wer selbst blaettert, hat die Rueckseitenaufnahme verlassen. Ohne
        // das zeigte der Zuschnitt beim naechsten Aufruf weiter die Rueckseite
        // und spraenge am Ende an einen Schritt zurueck, den der Benutzer
        // laengst hinter sich gelassen hat. Das bereits gespeicherte Bild
        // bleibt erhalten und wird uebertragen.
        ResetCaptureToBusinessCardFront();

        var index = StepIndex + direction;

        while (index >= 0 && index < _steps.Count && ShouldSkipStep(_steps[index].Kind))
        {
            index += direction;
        }

        if (index < 0 || index >= _steps.Count || index == StepIndex)
        {
            return;
        }

        StepIndex = index;
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }

    private static bool IsProgressOnlyStep(LeadWizardStepKind kind)
    {
        return kind == LeadWizardStepKind.BusinessCardAnalysis;
    }

    /// <summary>
    /// Schritte, die beim Blaettern uebersprungen werden.
    /// </summary>
    /// <remarks>
    /// Die QR-Pruefseite meldet "QR-Code erfolgreich gelesen". Ohne gelesenen
    /// Code stand dort ein gruener Haken ueber lauter Strichen - in beide
    /// Richtungen, denn aus den Kontaktdaten fuehrte Zurueck ebenfalls dorthin.
    /// </remarks>
    private bool ShouldSkipStep(LeadWizardStepKind kind) =>
        IsProgressOnlyStep(kind) ||
        (kind == LeadWizardStepKind.QrReview && !QrScanCompleted);

    [RelayCommand]
    private async Task FinishAsync()
    {
        if (IsFinishing || CurrentStepKind != LeadWizardStepKind.Summary || Lead is not { } lead)
        {
            return;
        }

        await RefreshRequiredFieldsAsync();
        if (CurrentStepKind != LeadWizardStepKind.Summary)
        {
            return;
        }

        await SaveAsync();
        if (CurrentStepKind != LeadWizardStepKind.Summary || !await CheckRequiredFieldsBeforeFinishAsync(lead))
        {
            return;
        }

        if (!await CheckRequiredLookupsBeforeFinishAsync())
        {
            return;
        }

        IsFinishing = true;
        if (lead.SyncStatus == "Draft")
        {
            lead.SyncStatus = "PendingUpload";
            await _localLeadService.SaveAsync(lead);
        }

        LeadSaveNotificationState.Set(LeadSaveNotificationKind.Syncing);
        await _navigationService.GoToHomeAsync();
        _ = SyncAfterFinishAsync();
    }

    private async Task<bool> CheckRequiredFieldsBeforeFinishAsync(LocalLead lead)
    {
        if (RequiredFields is not { } fields)
        {
            // Noch nie ein Regelstand vom Server angekommen - typischerweise der
            // erste Einsatz ohne Netz am Stand. Den Lead dort nicht
            // abschliessen zu koennen, half niemandem. Er wird gespeichert und
            // vor dem Upload trotzdem geprueft: Der Sync holt die Regeln und
            // laesst keinen ungeprueften Lead raus. Fehlt etwas, steht der Lead
            // mit Hinweis in den Entwuerfen.
            return true;
        }

        var missing = fields.FindMissing(lead);
        if (missing.Count == 0)
        {
            return true;
        }

        var index = _steps.FindIndex(candidate => missing.Any(key => LeadRequiredFields.StepFor(key) == candidate.Kind));
        if (index >= 0 && StepIndex != index)
        {
            StepIndex = index;
            UpdateStep();
            await EnsureCurrentStepDataLoadedAsync();
            missing = fields.FindMissing(lead, _steps[index].Kind);
        }

        RequiredFieldsError = LeadRequiredFields.FormatMissing(Texts.Language, missing);
        MissingRequiredFields = missing;
        return false;
    }

    private async Task SyncAfterFinishAsync()
    {
        try
        {
            var result = await _leadSyncService.SyncPendingAsync(LeadSyncTrigger.AfterLeadSave);

            if (result.Success)
            {
                LeadSaveNotificationState.Publish(LeadSaveNotificationKind.Synced);
                return;
            }

            var notificationKind = result.Synced > 0 && result.Failed == 0 && result.ImageFailed > 0
                ? LeadSaveNotificationKind.PartiallySynced
                : LeadSaveNotificationKind.LocalOnly;

            LeadSaveNotificationState.Publish(notificationKind);
        }
        catch
        {
            LeadSaveNotificationState.Publish(LeadSaveNotificationKind.LocalOnly);
        }
    }

    private void LoadFromLead()
    {
        if (Lead is null)
        {
            return;
        }

        var stored = ContactFields.From(Lead);

        _loadingLead = true;

        try
        {
            LoadFieldSources(Lead);
            WriteContactFields(string.IsNullOrWhiteSpace(stored.Country)
                ? stored with { Country = DefaultCountry }
                : stored);
            Salutation = Lead.Gender;
        }
        finally
        {
            _loadingLead = false;
        }

        VisitDay = Lead.VisitDay;
        WantsNewsletter = Lead.WantsNewsletter;
        FollowUpNotes = Lead.FollowUpNotes;
        FollowUpDate = Lead.FollowUpDate;
        FollowUpTime = Lead.FollowUpTime;
        var durationMinutes = Lead.FollowUpDurationMinutes ?? LocalLead.DefaultFollowUpDurationMinutes;
        FollowUpDurationInput = durationMinutes > 0 ? durationMinutes.ToString() : string.Empty;
        TradeFairHeaderText = string.IsNullOrWhiteSpace(Lead.TradeFair)
            ? Texts.Get("App_Name")
            : Texts.Format("Home_TradeFairHeaderFormat", Lead.TradeFair);
    }

    private async Task EnsureCurrentStepDataLoadedAsync()
    {
        if (_steps.Count == 0 || StepIndex < 0 || StepIndex >= _steps.Count)
        {
            return;
        }

        var kind = _steps[StepIndex].Kind;

        if (RequiresLookupItems(kind))
        {
            await EnsureLookupItemsLoadedAsync();
        }

        if (kind == LeadWizardStepKind.CropImage)
        {
            await EnsureCropImageLoadedAsync();
        }

        if (kind == LeadWizardStepKind.AnalyzeImage)
        {
            await EnsureAiDiagnosticsLoadedAsync();
        }

        if (kind == LeadWizardStepKind.Summary)
        {
            await BuildSummaryAsync();
        }

        if (kind is LeadWizardStepKind.Contact or LeadWizardStepKind.Address)
        {
            await PrepareFieldChecksAsync();
        }
    }

    private void UpdateStep()
    {
        if (_steps.Count == 0)
        {
            BuildSteps();
        }

        if (_steps.Count == 0)
        {
            StepTitle = Texts.Get("Wizard_Title");
            ProgressText = "";
            return;
        }

        if (StepIndex < 0)
        {
            StepIndex = 0;
        }

        if (StepIndex > _steps.Count - 1)
        {
            StepIndex = _steps.Count - 1;
        }

        var currentStep = _steps[StepIndex];

        CurrentStepKind = currentStep.Kind;
        StepTitle = currentStep.Title;
        ProgressText = Texts.Format("Wizard_StepProgressFormat", StepIndex + 1, _steps.Count);

        StepDescription = currentStep.Description;

        ShowBusinessCardStep = currentStep.Kind == LeadWizardStepKind.BusinessCardPhoto;
        ShowCropImageStep = currentStep.Kind == LeadWizardStepKind.CropImage;
        ShowBusinessCardAnalysisStep = currentStep.Kind == LeadWizardStepKind.BusinessCardAnalysis;
        ShowOcrStep = currentStep.Kind == LeadWizardStepKind.AnalyzeImage;
        ShowContactStep = currentStep.Kind == LeadWizardStepKind.Contact;

        ShowAddressStep = currentStep.Kind == LeadWizardStepKind.Address;
        UpdateCurrentLookupGroup();
        ShowSummaryStep = currentStep.Kind == LeadWizardStepKind.Summary;
        ShowQrScanStep = currentStep.Kind == LeadWizardStepKind.QrScan;
        ShowQrReviewStep = currentStep.Kind == LeadWizardStepKind.QrReview;

        if (ShowQrScanStep && QrScanCompleted)
        {
            // Wer zum Scanschritt zurueckblaettert, will einen weiteren Code
            // lesen. Ohne dieses Zuruecksetzen stand hier ein schwarzes
            // Kamerabild unter der Meldung "Kontaktdaten wurden erfolgreich
            // uebernommen". Die bereits uebernommenen Felder bleiben erhalten
            // und werden von einem neuen Scan nur dort ueberschrieben, wo er
            // selbst etwas liefert.
            ResetQrScanState();
        }

        IsQrScannerActive = ShowQrScanStep && !QrScanCompleted && IsQrCameraAvailable;

        if (!ShowQrScanStep)
        {
            // Sonst brennt die Taschenlampe nach dem Scan weiter.
            TurnOffQrCameraAids();
        }
        ShowCameraPhotoAction = currentStep.Kind == LeadWizardStepKind.BusinessCardPhoto &&
            _startMode != LeadStartMode.Gallery;
        ShowGalleryPhotoAction = currentStep.Kind == LeadWizardStepKind.BusinessCardPhoto &&
            _startMode == LeadStartMode.Gallery;

        var isAutomaticAnalysisStep = currentStep.Kind == LeadWizardStepKind.BusinessCardAnalysis;
        var isCropStep = currentStep.Kind == LeadWizardStepKind.CropImage;

        // Laeuft die Analyse, sperren die Schaltflaechen den Benutzer bewusst
        // aus. Steht sie still, darf dieser Schritt ihn nicht festhalten.
        IsBusinessCardAnalysisIdle = isAutomaticAnalysisStep && !IsAnalyzingBusinessCard;

        if (IsBusinessCardAnalysisIdle)
        {
            // Kopfzeile und Inhalt duerfen sich nicht widersprechen: laeuft
            // nichts, ist "Foto wird analysiert" schlicht falsch.
            StepTitle = Texts.Get("Analysis_StepTitleIdle");
            StepDescription = Texts.Get("Analysis_StepDescriptionIdle");
        }

        if (isCropStep && IsCapturingBusinessCardBack)
        {
            StepTitle = Texts.Get("Crop_BackStepTitle");
            StepDescription = Texts.Get("Crop_BackStepDescription");
        }

        CropApplyText = Texts.Get(IsCapturingBusinessCardBack ? "Crop_ApplyBack" : "Crop_Apply");
        CropUseOriginalText = Texts.Get(
            IsCapturingBusinessCardBack ? "Crop_UseOriginalBack" : "Crop_UseOriginal");

        // Die Rueckseite ist ein Angebot, kein Schritt: Sie steht dort, wo der
        // Benutzer die uebernommenen Felder sieht, und im stehenden
        // Analyseschritt, also genau dann, wenn die Vorderseite nichts hergab.
        ShowBusinessCardBackAction =
            _startMode is LeadStartMode.Photo or LeadStartMode.Gallery &&
            HasBusinessCardImage &&
            (currentStep.Kind == LeadWizardStepKind.Contact || IsBusinessCardAnalysisIdle);

        BusinessCardBackActionText = Texts.Get(HasBusinessCardBackImage
            ? "Photo_RecaptureBack"
            : "Photo_CaptureBack");

        // Vor dem Scan fuehrte "Weiter" auf die Pruefseite mit Erfolgsmeldung
        // und leeren Feldern. Wer nicht scannen kann oder will, nimmt den
        // ausdruecklichen Ausstieg im Scanschritt.
        var isQrScanStepWithoutResult =
            currentStep.Kind == LeadWizardStepKind.QrScan && !QrScanCompleted && !QrScanSkipped;

        CanGoPrevious = StepIndex > 0 && !IsAnalyzingBusinessCard;
        CanGoNext = StepIndex < _steps.Count - 1 &&
            !IsAnalyzingBusinessCard &&
            !isCropStep &&
            !isQrScanStepWithoutResult;
        CanFinish = StepIndex == _steps.Count - 1 && !IsAnalyzingBusinessCard;
        UpdateLookupDownloadPrompt();
    }

    private void MovePastCompletedBusinessCardFlowForExistingLead()
    {
        if (!_openedExistingLead ||
            _startMode is not (LeadStartMode.Photo or LeadStartMode.Gallery) ||
            !HasBusinessCardImage ||
            !HasAnyExtractedContactData())
        {
            return;
        }

        var contactIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.Contact);
        if (contactIndex >= 0)
        {
            StepIndex = contactIndex;
        }
    }

    private bool HasAnyExtractedContactData()
    {
        return !string.IsNullOrWhiteSpace(FirstName) ||
            !string.IsNullOrWhiteSpace(LastName) ||
            !string.IsNullOrWhiteSpace(Company) ||
            !string.IsNullOrWhiteSpace(JobTitle) ||
            !string.IsNullOrWhiteSpace(Email) ||
            !string.IsNullOrWhiteSpace(Phone) ||
            !string.IsNullOrWhiteSpace(Mobile) ||
            !string.IsNullOrWhiteSpace(Website) ||
            !string.IsNullOrWhiteSpace(Street) ||
            !string.IsNullOrWhiteSpace(ZipCode) ||
            !string.IsNullOrWhiteSpace(City);
    }

    private void UpdateLookupDownloadPrompt()
    {
        if (CurrentStepKind is not { } kind)
        {
            ShowLookupDownloadPrompt = false;
            return;
        }

        ShowLookupDownloadPrompt = kind == LeadWizardStepKind.LookupGroup &&
            CurrentLookupItems.Count == 0 &&
            _lookupItemsLoaded;

        if (ShowLookupDownloadPrompt &&
            !IsDownloadingLookups &&
            string.IsNullOrWhiteSpace(LookupDownloadText))
        {
            LookupDownloadText = Texts.Get("Lookup_MissingHint");
        }
    }

    private void UpdateLeadTitle()
    {
        if (!string.IsNullOrWhiteSpace(Company))
        {
            LeadTitle = Company;
            return;
        }

        var name = $"{FirstName} {LastName}".Trim();

        LeadTitle = string.IsNullOrWhiteSpace(name)
            ? Texts.Get("Lead_Unnamed")
            : name;
    }
}
