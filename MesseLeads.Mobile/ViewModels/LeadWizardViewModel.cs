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
        AuthSessionService authSessionService)
    {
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

            FirstName = parsed.FirstName ?? FirstName;
            LastName = parsed.LastName ?? LastName;
            Company = parsed.Company ?? Company;
            JobTitle = parsed.JobTitle ?? JobTitle;
            Email = parsed.Email ?? Email;
            Phone = parsed.Phone ?? Phone;
            Mobile = parsed.Mobile ?? Mobile;
            Website = parsed.Website ?? Website;
            Street = parsed.Street ?? Street;
            ZipCode = parsed.ZipCode ?? ZipCode;
            City = parsed.City ?? City;
            Country = parsed.Country ?? Country;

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

    [RelayCommand]
    private async Task AnalyzeBusinessCardPhotoAsync()
    {
        await AnalyzeBusinessCardPhotoCoreAsync(advanceAfterSuccess: false);
    }

    private async Task<bool> AnalyzeBusinessCardPhotoCoreAsync(bool advanceAfterSuccess)
    {
        if (Lead is null)
        {
            return false;
        }

        if (IsAnalyzingBusinessCard)
        {
            return false;
        }

        try
        {
            IsBusy = true;
            IsAnalyzingBusinessCard = true;
            AiStatusText = Texts.Get("Analysis_PhotoReading");
            ImageStatusText = Texts.Get("Analysis_PhotoAnalysing");
            UpdateStep();

            var image = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId);

            if (image is null || string.IsNullOrWhiteSpace(image.LocalFilePath))
            {
                AiStatusText = Texts.Get("Analysis_NoPhoto");
                ImageStatusText = Texts.Get("Analysis_NoPhoto");
                await MoveAfterFailedAutomaticBusinessCardAnalysisAsync(advanceAfterSuccess);
                return false;
            }

            ClearAiExecutionDiagnostics();
            var ocrWatch = System.Diagnostics.Stopwatch.StartNew();
            var rawText = await _visionService.ReadBusinessCardAsync(image.LocalFilePath);
            ocrWatch.Stop();

            if (string.IsNullOrWhiteSpace(rawText))
            {
                AiStatusText = Texts.Get("Analysis_NoText");
                ImageStatusText = Texts.Get("Analysis_NoText");
                await MoveAfterFailedAutomaticBusinessCardAnalysisAsync(advanceAfterSuccess);
                return false;
            }

            OcrRawText = rawText;
            AiStatusText = Texts.Get("Analysis_TextRecognised");

            var result = await _localAiService.ReadBusinessCardAsync(rawText);
            result.OcrDurationMs = ocrWatch.ElapsedMilliseconds;
            ApplyAiDiagnostics(result);

            ApplyAnalysisResult(result);

            AiStatusText = Texts.Format("Analysis_DoneFormat", result.Engine);
            ImageStatusText = Texts.Get("Analysis_PhotoDone");

            await SaveAsync();

            if (advanceAfterSuccess)
            {
                await MoveAfterAutomaticBusinessCardAnalysisAsync();
            }

            return true;
        }
        catch (Exception ex)
        {
            HasAiError = true;
            AiErrorText = $"{ex.GetType().Name}: {ex.Message}";
            AiStatusText = Texts.Format("Analysis_ErrorFormat", ex.Message);
            ImageStatusText = Texts.Format("Analysis_ErrorFormat", ex.Message);

            if (advanceAfterSuccess)
            {
                await MoveAfterAutomaticBusinessCardAnalysisAsync();
            }

            return false;
        }
        finally
        {
            IsAnalyzingBusinessCard = false;
            IsBusy = false;
            UpdateStep();
        }
    }

    /// <summary>
    /// Was die letzte Auswertung in welches Feld geschrieben hat.
    /// </summary>
    private readonly Dictionary<string, string> _analysisValues = [];

    /// <summary>
    /// Uebernimmt das Ergebnis einer Kartenauswertung in die Felder.
    /// </summary>
    /// <remarks>
    /// Frueher ueberschrieb jede Auswertung alles, was sie fand - auch Felder,
    /// die der Benutzer gerade korrigiert hatte. Die lokalen Regeln setzen
    /// ausserdem immer "Deutschland", eine erneute Analyse warf also auch ein
    /// bewusst gewaehltes Land weg.
    ///
    /// Jetzt fuellt sie leere Felder und ersetzt nur, was eine fruehere
    /// Auswertung eingetragen hat und seitdem unveraendert ist. Was der
    /// Benutzer selbst eingegeben oder geaendert hat, bleibt stehen.
    /// </remarks>
    private void ApplyAnalysisResult(BusinessCardAiResult result)
    {
        FirstName = MergeAnalysed(nameof(FirstName), FirstName, result.FirstName);
        LastName = MergeAnalysed(nameof(LastName), LastName, result.LastName);
        Company = MergeAnalysed(nameof(Company), Company, result.Company);
        JobTitle = MergeAnalysed(nameof(JobTitle), JobTitle, result.JobTitle);
        Email = MergeAnalysed(nameof(Email), Email, result.Email);
        Phone = MergeAnalysed(nameof(Phone), Phone, result.Phone);
        Mobile = MergeAnalysed(nameof(Mobile), Mobile, result.Mobile);
        Website = MergeAnalysed(nameof(Website), Website, result.Website);
        Street = MergeAnalysed(nameof(Street), Street, result.Street);
        ZipCode = MergeAnalysed(nameof(ZipCode), ZipCode, result.ZipCode);
        City = MergeAnalysed(nameof(City), City, result.City);
        Country = MergeAnalysed(nameof(Country), Country, result.Country);
    }

    private string? MergeAnalysed(string field, string? current, string? analysed)
    {
        if (string.IsNullOrWhiteSpace(analysed))
        {
            return current;
        }

        var replaceable = string.IsNullOrWhiteSpace(current) ||
                          (_analysisValues.TryGetValue(field, out var previous) &&
                           string.Equals(previous, current, StringComparison.Ordinal));

        if (!replaceable)
        {
            return current;
        }

        _analysisValues[field] = analysed;
        return analysed;
    }

    private async Task MoveAfterFailedAutomaticBusinessCardAnalysisAsync(bool shouldMove)
    {
        if (!shouldMove)
        {
            return;
        }

        await MoveAfterAutomaticBusinessCardAnalysisAsync();
    }

    private async Task MoveAfterAutomaticBusinessCardAnalysisAsync()
    {
        var targetKind = IsAdmin
            ? LeadWizardStepKind.AnalyzeImage
            : LeadWizardStepKind.Contact;

        var targetIndex = _steps.FindIndex(x => x.Kind == targetKind);
        if (targetIndex < 0)
        {
            return;
        }

        StepIndex = targetIndex;
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }

    [RelayCommand]
    private async Task RunLocalAiAsync()
    {
        if (Lead is null)
        {
            return;
        }

        try
        {
            AiStatusText = Texts.Get("Analysis_LocalAiRunning");

            // Übergangslösung:
            // Bis echte OCR/LLM angebunden ist, nutzen wir hier testweise vorhandenen OCR-Text.
            // Später kommt hier: Bild -> OCR/Vision-Modell -> Rohtext -> LLM.
            var inputText = string.IsNullOrWhiteSpace(OcrRawText)
                ? BuildTemporaryTextFromCurrentFields()
                : OcrRawText;

            ClearAiExecutionDiagnostics();
            var result = await _localAiService.ReadBusinessCardAsync(inputText);
            ApplyAiDiagnostics(result);

            ApplyAnalysisResult(result);

            AiStatusText = Texts.Format("Analysis_FieldsAppliedFormat", result.Engine);

            await SaveAsync();
        }
        catch (Exception ex)
        {
            HasAiError = true;
            AiErrorText = $"{ex.GetType().Name}: {ex.Message}";
            AiStatusText = Texts.Format("Analysis_AiErrorFormat", ex.Message);
        }
    }

    private async Task RefreshAiDiagnosticsAsync()
    {
        try
        {
            var snapshot = await _aiDiagnosticsService.GetSnapshotAsync();
            AiRuntimeStatus = snapshot.RuntimeStatus;
            AiModelStatus = snapshot.ModelStatus;
            AiModelPath = snapshot.ModelPath;
        }
        catch (Exception ex)
        {
            AiRuntimeStatus = Texts.Get("Analysis_RuntimeStatusUnknown");
            AiModelStatus = Texts.Get("Analysis_ModelStatusUnknown");
            AiErrorText = Texts.Format("Analysis_DiagnosticsErrorFormat", ex.GetType().Name, ex.Message);
            HasAiError = true;
        }
    }

    private void ClearAiExecutionDiagnostics()
    {
        AiEngineText = Texts.Get("Analysis_Running");
        AiTimingText = Texts.Get("Analysis_TimingRunning");
        AiRawResponse = string.Empty;
        AiParsedJson = string.Empty;
        AiErrorText = string.Empty;
        HasAiRawResponse = false;
        HasAiParsedJson = false;
        HasAiError = false;
    }

    private void ApplyAiDiagnostics(BusinessCardAiResult result)
    {
        AiEngineText = result.UsedFallback
            ? Texts.Format("Analysis_EngineFallbackFormat", result.Engine)
            : result.Engine;

        AiRuntimeStatus = Texts.Get(result.NativeRuntimeAvailable
            ? "Analysis_RuntimeAvailable"
            : "Analysis_RuntimeUnavailable");

        if (!string.IsNullOrWhiteSpace(result.ModelStatus))
        {
            AiModelStatus = result.ModelStatus;
        }

        if (!string.IsNullOrWhiteSpace(result.ModelPath))
        {
            AiModelPath = result.ModelPath;
        }

        AiRawResponse = result.GeneratedText;
        AiParsedJson = result.ParsedJson;
        AiErrorText = result.DiagnosticError ?? string.Empty;
        HasAiRawResponse = !string.IsNullOrWhiteSpace(AiRawResponse);
        HasAiParsedJson = !string.IsNullOrWhiteSpace(AiParsedJson);
        HasAiError = !string.IsNullOrWhiteSpace(AiErrorText);

        var timings = new List<string>();
        if (result.OcrDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingOcrFormat", FormatDuration(result.OcrDurationMs)));
        if (result.ModelPreparationDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingModelFormat", FormatDuration(result.ModelPreparationDurationMs)));
        if (result.InferenceDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingInferenceFormat", FormatDuration(result.InferenceDurationMs)));
        if (result.JsonParsingDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingJsonFormat", FormatDuration(result.JsonParsingDurationMs)));
        if (result.TotalDurationMs > 0) timings.Add(Texts.Format("Analysis_TimingTotalFormat", FormatDuration(result.TotalDurationMs)));
        if (result.PromptLength > 0) timings.Add(Texts.Format("Analysis_TimingPromptFormat", result.PromptLength.ToString("N0")));

        AiTimingText = timings.Count > 0
            ? string.Join(" · ", timings)
            : Texts.Get("Analysis_NoTiming");
    }

    private static string FormatDuration(long milliseconds)
    {
        return milliseconds < 1000
            ? $"{milliseconds} ms"
            : $"{milliseconds / 1000d:0.00} s";
    }

    private string BuildTemporaryTextFromCurrentFields()
    {
        return string.Join(Environment.NewLine, new[]
        {
        FirstName,
        LastName,
        Company,
        JobTitle,
        Email,
        Phone,
        Mobile,
        Website,
        Street,
        ZipCode,
        City,
        Country
    }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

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
        new[]
        {
            contact.FirstName, contact.LastName, contact.Company, contact.JobTitle,
            contact.Email, contact.Phone, contact.Mobile, contact.Website,
            contact.Street, contact.ZipCode, contact.City, contact.Country
        }.Count(value => !string.IsNullOrWhiteSpace(value));

    /// <summary>
    /// Uebernimmt Angaben der Rueckseite und liefert, wie viele Felder dadurch
    /// dazugekommen sind.
    /// </summary>
    /// <remarks>
    /// Nur in leere Felder: Die Vorderseite ist die Seite, die der Benutzer
    /// bewusst fotografiert hat, und ihr Ergebnis hat er auf dem Kontaktschritt
    /// bereits gesehen. Die Rueckseite haette sonst stillschweigend
    /// ueberschrieben, was dort schon richtig stand - und sie ist die
    /// unsicherere Quelle, der Code noch am ehesten, der gelesene Text am
    /// wenigsten.
    ///
    /// Das Land zaehlt dabei nie mit: Es ist vorbelegt und damit nie leer.
    /// </remarks>
    private int FillEmptyContactFields(
        string? firstName,
        string? lastName,
        string? company,
        string? jobTitle,
        string? email,
        string? phone,
        string? mobile,
        string? website,
        string? street,
        string? zipCode,
        string? city,
        string? country)
    {
        (Func<string?> Read, Action<string?> Write, string? Value)[] fields =
        [
            (() => FirstName, value => FirstName = value, firstName),
            (() => LastName, value => LastName = value, lastName),
            (() => Company, value => Company = value, company),
            (() => JobTitle, value => JobTitle = value, jobTitle),
            (() => Email, value => Email = value, email),
            (() => Phone, value => Phone = value, phone),
            (() => Mobile, value => Mobile = value, mobile),
            (() => Website, value => Website = value, website),
            (() => Street, value => Street = value, street),
            (() => ZipCode, value => ZipCode = value, zipCode),
            (() => City, value => City = value, city),
            (() => Country, value => Country = value, country)
        ];

        var filled = 0;

        foreach (var field in fields)
        {
            if (string.IsNullOrWhiteSpace(field.Value) || !string.IsNullOrWhiteSpace(field.Read()))
            {
                continue;
            }

            field.Write(field.Value);
            filled++;
        }

        return filled;
    }

    /// <summary>
    /// Ist ueberhaupt noch etwas zu gewinnen?
    /// </summary>
    /// <remarks>
    /// Der Textlauf kostet Sekunden auf dem Geraet. Steht alles schon da,
    /// waere er verschenkte Wartezeit am Messestand. Das Land bleibt
    /// aussen vor, es ist vorbelegt.
    /// </remarks>
    private bool HasEmptyContactField() =>
        new[]
        {
            FirstName, LastName, Company, JobTitle, Email, Phone, Mobile, Website,
            Street, ZipCode, City
        }.Any(string.IsNullOrWhiteSpace);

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

            var result = await _localAiService.ReadBusinessCardAsync(rawText, BusinessCardSide.Back);

            return FillEmptyContactFields(
                result.FirstName, result.LastName, result.Company, result.JobTitle,
                result.Email, result.Phone, result.Mobile, result.Website,
                result.Street, result.ZipCode, result.City, result.Country);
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
            ? FillEmptyContactFields(
                contact.FirstName, contact.LastName, contact.Company, contact.JobTitle,
                contact.Email, contact.Phone, contact.Mobile, contact.Website,
                contact.Street, contact.ZipCode, contact.City, contact.Country)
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
        lead.FirstName = FirstName;
        lead.LastName = LastName;
        lead.Company = Company;
        lead.JobTitle = JobTitle;
        lead.Email = Email;
        lead.Phone = Phone;
        lead.Mobile = Mobile;
        lead.Website = Website;

        lead.Street = Street;
        lead.ZipCode = ZipCode;
        lead.City = City;
        lead.Country = Country;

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

    [RelayCommand]
    private async Task ToggleSelectionAsync(SelectableLookupItem? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsSelected = !item.IsSelected;

        // Einfachauswahl: der Server nimmt hoechstens einen Eintrag des Bereichs an.
        if (item.IsSelected && item.IsSingleSelection)
        {
            ClearOtherSelections(item);
        }

        await SaveAsync();
    }

    private void ClearOtherSelections(SelectableLookupItem chosen)
    {
        if (!_itemsByGroup.TryGetValue(chosen.Group, out var items))
        {
            return;
        }

        foreach (var other in items)
        {
            if (!ReferenceEquals(other, chosen))
            {
                other.IsSelected = false;
            }
        }
    }

    [RelayCommand]
    private async Task ToggleOptionAsync(SelectableLookupOption? option)
    {
        if (option is null)
        {
            return;
        }

        option.IsSelected = !option.IsSelected;
        option.Owner?.RefreshSelectionState();
        await SaveAsync();
    }

    [RelayCommand]
    private async Task ChooseOptionAAsync(SelectableLookupItem? item)
    {
        if (item is null)
        {
            return;
        }

        item.SelectedOption = item.SelectedOption == item.OptionA ? null : item.OptionA;
        item.IsSelected = !string.IsNullOrEmpty(item.SelectedOption);
        await SaveAsync();
    }

    [RelayCommand]
    private async Task ChooseOptionBAsync(SelectableLookupItem? item)
    {
        if (item is null)
        {
            return;
        }

        item.SelectedOption = item.SelectedOption == item.OptionB ? null : item.OptionB;
        item.IsSelected = !string.IsNullOrEmpty(item.SelectedOption);
        await SaveAsync();
    }

    [RelayCommand]
    private async Task SaveTextAsync()
    {
        await SaveAsync();
    }

    private void LoadFromLead()
    {
        if (Lead is null)
        {
            return;
        }

        Salutation = Lead.Gender;
        FirstName = Lead.FirstName;
        LastName = Lead.LastName;
        Company = Lead.Company;
        JobTitle = Lead.JobTitle;
        Email = Lead.Email;
        Phone = Lead.Phone;
        Mobile = Lead.Mobile;
        Website = Lead.Website;

        Street = Lead.Street;
        ZipCode = Lead.ZipCode;
        City = Lead.City;
        Country = string.IsNullOrWhiteSpace(Lead.Country)
            ? DefaultCountry
            : Lead.Country;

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

    private async Task LoadLookupItemsAsync()
    {
        _itemsByGroup.Clear();

        foreach (var group in _lookupGroups)
        {
            var items = new ObservableCollection<SelectableLookupItem>();
            await AddLookupGroupAsync(group, items);
            _itemsByGroup[group.Key] = items;
        }

        UpdateCurrentLookupGroup();
        UpdateLookupDownloadPrompt();
    }

    private void UpdateCurrentLookupGroup()
    {
        var step = StepIndex >= 0 && StepIndex < _steps.Count
            ? _steps[StepIndex]
            : null;

        var groupKey = step?.Kind == LeadWizardStepKind.LookupGroup
            ? step.GroupKey
            : null;

        CurrentLookupItems = groupKey is not null && _itemsByGroup.TryGetValue(groupKey, out var items)
            ? items
            : [];

        CurrentGroupIsSingleSelection = CurrentLookupItems.Any(x => x.IsSingleSelection);
        CurrentGroupIsRequired = FindLookupGroup(groupKey)?.IsRequired == true;
        CurrentGroupRequiredHint = Texts.Get(CurrentGroupIsSingleSelection
            ? "Lookup_GroupRequiredHint"
            : "Lookup_GroupRequiredAnyHint");
        ShowFollowUpNotes = groupKey == FollowUpGroupKey;
        UpdateFollowUpAppointmentVisibility();
    }

    private void UpdateFollowUpAppointmentVisibility()
    {
        ShowFollowUpAppointment = ShowFollowUpNotes && CurrentLookupItems.Any(IsFollowUpSelected);
    }

    private LocalLookupGroup? FindLookupGroup(string? groupKey) =>
        groupKey is null ? null : _lookupGroups.FirstOrDefault(x => x.Key == groupKey);

    /// <summary>
    /// Pflichtangaben eines Auswahlbereichs, die noch fehlen.
    /// </summary>
    /// <remarks>
    /// Der Bereich kann als Ganzes Pflicht sein: Dann muss irgendein Eintrag
    /// einen Wert tragen, und die Meldung nennt den Bereich. Wo nur ein
    /// Eintrag waehlbar ist, bleibt es dabei - dort zaehlt allein, ob etwas
    /// gewaehlt ist.
    ///
    /// Davon unabhaengig traegt jeder einzelne Eintrag seine eigene Pflicht
    /// und wird fuer sich geprueft: das Ankreuzfeld muss gesetzt, die
    /// Mehrfachauswahl bedient, das Entweder-oder entschieden und das
    /// Textfeld beschriftet sein.
    ///
    /// Ohne heruntergeladene Stammdaten gibt es nichts zu erzwingen; dann
    /// haelt die Pruefung niemanden auf.
    /// </remarks>
    private IReadOnlyList<string> FindMissingLookupEntries(string? groupKey, bool markEntries = true)
    {
        if (groupKey is null ||
            !_itemsByGroup.TryGetValue(groupKey, out var items) ||
            items.Count == 0 ||
            FindLookupGroup(groupKey) is not { } group)
        {
            return [];
        }

        if (group.IsSingleSelection)
        {
            return group.IsRequired && !items.Any(x => x.IsSelected)
                ? [Texts.Localize(group.Label, group.LabelEn)]
                : [];
        }

        var missing = new List<string>();

        foreach (var item in items.Where(x => x.IsRequired && !x.HasValue))
        {
            if (markEntries)
            {
                item.HasRequiredError = true;
            }

            missing.Add(item.DisplayLabel);
        }

        // Der Bereich als Ganzes verlangt nur, dass irgendwo ein Wert steht.
        // Ist schon ein einzelner Eintrag angemahnt, fuehrt dessen Wert den
        // Bereich mit heraus - dann bleibt die Meldung ungenannt, statt
        // dieselbe Luecke ein zweites Mal zu nennen.
        if (group.IsRequired && missing.Count == 0 && !items.Any(x => x.HasValue))
        {
            missing.Add(Texts.Localize(group.Label, group.LabelEn));
        }

        return missing;
    }

    private string FormatMissingLookupEntries(IReadOnlyList<string> missing) =>
        Texts.Format("Wizard_MissingRequiredFieldsFormat", string.Join(", ", missing));

    /// <summary>
    /// Prueft die Pflichtangaben aller Auswahlbereiche vor dem Speichern.
    /// </summary>
    /// <remarks>
    /// Der Benutzer kann einen Bereich ueberspringen, indem er den Lead aus
    /// einem spaeteren Schritt heraus speichert. Fehlt dort etwas, fuehrt ihn
    /// die Pruefung auf den Bereich zurueck - die Meldung allein auf der
    /// Zusammenfassung sagte ihm nicht, wohin.
    /// </remarks>
    private async Task<bool> CheckRequiredLookupsBeforeFinishAsync()
    {
        await EnsureLookupItemsLoadedAsync();

        for (var index = 0; index < _steps.Count; index++)
        {
            if (_steps[index].Kind != LeadWizardStepKind.LookupGroup)
            {
                continue;
            }

            if (FindMissingLookupEntries(_steps[index].GroupKey, markEntries: false) is not { Count: > 0 })
            {
                continue;
            }

            if (StepIndex != index)
            {
                StepIndex = index;
                UpdateStep();
                await EnsureCurrentStepDataLoadedAsync();
            }

            // Erst nach dem Schrittwechsel markieren und melden: Ein neuer
            // Schritt beginnt ohne Beanstandung und raeumt beides wieder weg.
            RequiredFieldsError = FormatMissingLookupEntries(
                FindMissingLookupEntries(_steps[index].GroupKey));

            return false;
        }

        return true;
    }

    private static bool IsFollowUpSelected(SelectableLookupItem item) =>
        item.ShowText ? !string.IsNullOrWhiteSpace(item.TextValue) : item.IsSelected;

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
    }

    [ObservableProperty]
    private IReadOnlyList<LeadSummarySection> summarySections = [];

    [ObservableProperty]
    private string summaryInitials = "";

    [ObservableProperty]
    private string summaryHeadline = "";

    [ObservableProperty]
    private string? summarySubline;

    [ObservableProperty]
    private string? summaryFrontImagePath;

    [ObservableProperty]
    private string? summaryBackImagePath;

    public bool HasSummarySubline => !string.IsNullOrWhiteSpace(SummarySubline);

    public bool HasSummaryImages =>
        !string.IsNullOrWhiteSpace(SummaryFrontImagePath) ||
        !string.IsNullOrWhiteSpace(SummaryBackImagePath);

    public bool HasSummaryFrontImage => !string.IsNullOrWhiteSpace(SummaryFrontImagePath);

    public bool HasSummaryBackImage => !string.IsNullOrWhiteSpace(SummaryBackImagePath);

    partial void OnSummarySublineChanged(string? value) => OnPropertyChanged(nameof(HasSummarySubline));

    partial void OnSummaryFrontImagePathChanged(string? value)
    {
        OnPropertyChanged(nameof(HasSummaryImages));
        OnPropertyChanged(nameof(HasSummaryFrontImage));
    }

    partial void OnSummaryBackImagePathChanged(string? value)
    {
        OnPropertyChanged(nameof(HasSummaryImages));
        OnPropertyChanged(nameof(HasSummaryBackImage));
    }

    /// <summary>
    /// Stellt zusammen, was die Zusammenfassung zeigt.
    /// </summary>
    /// <remarks>
    /// Die Seite zeigte frueher nur Name, Firma, E-Mail und Telefon. Wer vor
    /// dem Speichern pruefen wollte, was er im Auswahlbereich angekreuzt hatte,
    /// musste zurueckblaettern. Jetzt steht alles da, je Abschnitt mit einem
    /// Sprung zum passenden Schritt.
    /// </remarks>
    private async Task BuildSummaryAsync()
    {
        var name = string.Join(" ", new[] { Salutation, FirstName, LastName }
            .Where(x => !string.IsNullOrWhiteSpace(x))).Trim();

        SummaryHeadline = !string.IsNullOrWhiteSpace($"{FirstName}{LastName}")
            ? name
            : !string.IsNullOrWhiteSpace(Company) ? Company! : Texts.Get("Lead_Unnamed");

        SummarySubline = string.IsNullOrWhiteSpace($"{FirstName}{LastName}")
            ? JobTitle
            : string.Join(" · ", new[] { JobTitle, Company }.Where(x => !string.IsNullOrWhiteSpace(x)));

        SummaryInitials = BuildInitials(SummaryHeadline);

        var sections = new List<LeadSummarySection>();
        var contactIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.Contact);
        var addressIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.Address);

        if (contactIndex >= 0)
        {
            sections.Add(CreateSection(
                Texts.Get("Summary_SectionContact"),
                contactIndex,
                FieldRow(nameof(LocalLead.Company), Company),
                FieldRow(nameof(LocalLead.JobTitle), JobTitle),
                FieldRow(nameof(LocalLead.Email), Email),
                FieldRow(nameof(LocalLead.Phone), Phone),
                FieldRow(nameof(LocalLead.Mobile), Mobile),
                FieldRow(nameof(LocalLead.Website), Website)));
        }

        if (addressIndex >= 0)
        {
            var cityLine = string.Join(" ", new[] { ZipCode, City }
                .Where(x => !string.IsNullOrWhiteSpace(x)));

            sections.Add(CreateSection(
                Texts.Get("Summary_SectionAddress"),
                addressIndex,
                FieldRow(nameof(LocalLead.Street), Street),
                string.IsNullOrWhiteSpace(cityLine)
                    ? null
                    : new LeadSummaryRow(Texts.Get("Summary_CityLine"), cityLine),
                FieldRow(nameof(LocalLead.Country), Country)));
        }

        for (var index = 0; index < _steps.Count; index++)
        {
            var step = _steps[index];

            if (step.Kind != LeadWizardStepKind.LookupGroup || step.GroupKey is null)
            {
                continue;
            }

            var rows = new List<LeadSummaryRow?>();

            if (_itemsByGroup.TryGetValue(step.GroupKey, out var items))
            {
                rows.AddRange(items.Where(x => x.HasValue).Select(SelectionRow));
            }

            if (step.GroupKey == FollowUpGroupKey)
            {
                if (FollowUpAppointmentStart is { } start && FollowUpAppointmentEnd is { } end)
                {
                    rows.Add(new LeadSummaryRow(
                        Texts.Get("Summary_FollowUpAppointment"),
                        Texts.Format("Summary_AppointmentValueFormat", start, end)));
                }

                if (!string.IsNullOrWhiteSpace(FollowUpNotes))
                {
                    rows.Add(new LeadSummaryRow(Texts.Get("Lookup_FollowUpNote"), FollowUpNotes.Trim()));
                }
            }

            sections.Add(CreateSection(step.Title, index, [.. rows]));
        }

        SummarySections = sections;

        await LoadSummaryImagesAsync();
    }

    private LeadSummarySection CreateSection(string title, int stepIndex, params LeadSummaryRow?[] rows) => new()
    {
        Title = title,
        StepIndex = stepIndex,
        Rows = rows.OfType<LeadSummaryRow>().ToList(),
        EmptyText = Texts.Get("Summary_Empty"),
        EditText = Texts.Get("Summary_Edit")
    };

    private static LeadSummaryRow? FieldRow(string field, string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : new LeadSummaryRow(Texts.Get(LeadRequiredFields.LabelKeyFor(field)), value.Trim());

    private static LeadSummaryRow SelectionRow(SelectableLookupItem item)
    {
        string? detail = null;

        if (item.ShowText)
        {
            detail = item.TextValue?.Trim();
        }
        else if (item.ShowEitherOr)
        {
            detail = item.OptionAChosen ? item.DisplayOptionA
                : item.OptionBChosen ? item.DisplayOptionB
                : item.SelectedOption;
        }
        else if (item.ShowOptions)
        {
            detail = string.Join(", ", item.Options.Where(x => x.IsSelected).Select(x => x.DisplayValue));
        }

        return string.IsNullOrWhiteSpace(detail)
            ? new LeadSummaryRow("", "✓  " + item.DisplayLabel)
            : new LeadSummaryRow(item.DisplayLabel, detail);
    }

    private static string BuildInitials(string text)
    {
        var letters = text
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => char.IsLetter(x[0]))
            .Select(x => char.ToUpperInvariant(x[0]))
            .ToList();

        return letters.Count switch
        {
            0 => "?",
            1 => letters[0].ToString(),
            _ => $"{letters[0]}{letters[^1]}"
        };
    }

    private async Task LoadSummaryImagesAsync()
    {
        if (Lead is null)
        {
            SummaryFrontImagePath = null;
            SummaryBackImagePath = null;
            return;
        }

        try
        {
            var front = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId);
            var back = await _imageService.GetLatestBusinessCardImageAsync(
                Lead.LocalId,
                LocalLeadImageService.BusinessCardBackImageType);

            SummaryFrontImagePath = ExistingPath(front?.LocalFilePath);
            SummaryBackImagePath = ExistingPath(back?.LocalFilePath);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Fotos fuer die Zusammenfassung nicht ladbar: " + ex);
            SummaryFrontImagePath = null;
            SummaryBackImagePath = null;
        }
    }

    private static string? ExistingPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? path : null;

    /// <summary>
    /// Springt aus der Zusammenfassung zum Schritt eines Abschnitts.
    /// </summary>
    [RelayCommand]
    private async Task EditSummarySectionAsync(LeadSummarySection? section)
    {
        if (section is null || section.StepIndex < 0 || section.StepIndex >= _steps.Count)
        {
            return;
        }

        await SaveAsync();
        ClearRequiredFieldsNotice();
        ResetCaptureToBusinessCardFront();
        StepIndex = section.StepIndex;
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }

    private async Task EnsureLookupItemsLoadedAsync()
    {
        if (_lookupItemsLoaded)
        {
            return;
        }

        await LoadLookupItemsAsync();
        LoadSelectionsFromLead();
        _lookupItemsLoaded = true;
        UpdateLookupDownloadPrompt();
    }

    [RelayCommand]
    private async Task DownloadLookupsAsync()
    {
        if (IsDownloadingLookups)
        {
            return;
        }

        try
        {
            IsDownloadingLookups = true;
            LookupDownloadText = Texts.Get("Settings_MasterDataLoading");

            var count = await _lookupSyncService.DownloadAsync();
            _lookupGroups = await _lookupSyncService.GetGroupsAsync(Lead?.TradeFairKey);
            RebuildStepsPreservingPosition();
            _lookupItemsLoaded = false;
            await EnsureLookupItemsLoadedAsync();

            LookupDownloadText = count == 0
                ? Texts.Get("Lookup_NoneFromServer")
                : Texts.Format("Settings_MasterDataDownloadedFormat", count);
        }
        catch (Exception ex)
        {
            LookupDownloadText = Texts.Format("Lookup_DownloadFailedFormat", ex.Message);
        }
        finally
        {
            IsDownloadingLookups = false;
            UpdateLookupDownloadPrompt();
        }
    }

    private async Task EnsureAiDiagnosticsLoadedAsync()
    {
        if (_aiDiagnosticsLoaded)
        {
            return;
        }

        await RefreshAiDiagnosticsAsync();
        _aiDiagnosticsLoaded = true;
    }

    private static bool RequiresLookupItems(LeadWizardStepKind kind)
    {
        // Die Zusammenfassung zeigt die gewaehlten Eintraege, braucht die
        // Stammdaten also auch - etwa wenn ein Entwurf direkt dort weitergeht.
        return kind is LeadWizardStepKind.LookupGroup or LeadWizardStepKind.Summary;
    }

    private async Task AddLookupGroupAsync(
        LocalLookupGroup group,
        ObservableCollection<SelectableLookupItem> target)
    {
        var items = await _lookupSyncService.GetByGroupAsync(group.Key, Lead?.TradeFairKey);

        foreach (var item in items)
        {
            var selectable = new SelectableLookupItem
            {
                Group = item.Group,
                Key = item.Key,
                Label = item.Label,
                LabelEn = item.LabelEn,
                FieldType = item.FieldType,
                OptionA = item.OptionA,
                OptionAEn = item.OptionAEn,
                OptionB = item.OptionB,
                OptionBEn = item.OptionBEn,
                IsSingleSelection = group.IsSingleSelection,
                IsRequired = item.IsRequired
            };

            selectable.SetOptions(
                LocalLookupItem.ParseOptions(item.Options),
                LocalLookupItem.ParseOptionsKeepEmpty(item.OptionsEn));

            if (group.Key == FollowUpGroupKey)
            {
                selectable.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName is nameof(SelectableLookupItem.IsSelected) or nameof(SelectableLookupItem.TextValue))
                    {
                        UpdateFollowUpAppointmentVisibility();
                    }
                };
            }

            target.Add(selectable);
        }
    }

    private void LoadSelectionsFromLead()
    {
        if (Lead is null || string.IsNullOrWhiteSpace(Lead.SelectionsJson))
        {
            return;
        }

        var selections = ReadSavedSelections();
        foreach (var items in _itemsByGroup.Values)
        {
            ApplySelections(items, selections);
        }

        UpdateFollowUpAppointmentVisibility();
    }

    private List<LocalSelection> ReadSavedSelections()
    {
        try
        {
            return JsonSerializer.Deserialize<List<LocalSelection>>(Lead?.SelectionsJson ?? "[]") ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void ApplySelections(
        IEnumerable<SelectableLookupItem> items,
        IEnumerable<LocalSelection> selections)
    {
        foreach (var item in items)
        {
            if (item.HasOptions && !item.IsSingleSelection)
            {
                var chosen = selections
                    .Where(x => x.Group == item.Group && x.Key == item.Key)
                    .Select(x => x.Value)
                    .ToList();

                foreach (var option in item.Options)
                {
                    option.IsSelected = chosen.Contains(option.Value);
                }

                item.RefreshSelectionState();
                continue;
            }

            var selection = selections.FirstOrDefault(x =>
                x.Group == item.Group &&
                x.Key == item.Key);

            if (selection is null)
            {
                continue;
            }

            if (item.IsSingleSelection)
            {
                item.IsSelected = true;
                continue;
            }

            switch (item.FieldType)
            {
                case 1: // Entweder-oder
                    item.SelectedOption = selection.Value;
                    item.IsSelected = !string.IsNullOrEmpty(selection.Value);
                    break;

                case 2: // Textfeld
                    item.TextValue = selection.Value;
                    item.IsSelected = !string.IsNullOrEmpty(selection.Value);
                    break;

                default: // Auswahl
                    item.IsSelected = true;
                    break;
            }
        }

        KeepOnlyFirstSelection(items);
    }

    /// <summary>
    /// Entwuerfe koennen aus einer Zeit stammen, in der der Bereich noch
    /// Mehrfachauswahl war. Dann bleibt der erste gewaehlte Eintrag stehen.
    /// </summary>
    private static void KeepOnlyFirstSelection(IEnumerable<SelectableLookupItem> items)
    {
        var alreadySelected = false;

        foreach (var item in items)
        {
            if (!item.IsSingleSelection || !item.IsSelected)
            {
                continue;
            }

            item.IsSelected = !alreadySelected;
            alreadySelected = true;
        }
    }

    private string BuildSelectionsJson()
    {
        var selections = new List<LocalSelection>();

        foreach (var items in _itemsByGroup.Values)
        {
            AddSelected(items, selections);
        }

        if (!_itemsByGroup.TryGetValue(FollowUpGroupKey, out var followUpItems) || followUpItems.Count == 0)
        {
            selections.AddRange(ReadSavedSelections().Where(x => x.Group == FollowUpGroupKey));
        }

        return JsonSerializer.Serialize(selections);
    }

    private static void AddSelected(
        IEnumerable<SelectableLookupItem> source,
        ICollection<LocalSelection> target)
    {
        foreach (var item in source)
        {
            // Mehrfachauswahl: je gewaehlter Option eine eigene Auswahl - so nimmt
            // der Server sie auch aus dem Self-Service-Portal entgegen.
            if (item.IsSingleSelection)
            {
                if (item.IsSelected)
                {
                    target.Add(new LocalSelection
                    {
                        Group = item.Group,
                        Key = item.Key,
                        Value = item.Label
                    });
                }

                continue;
            }

            if (item.HasOptions)
            {
                foreach (var option in item.Options.Where(x => x.IsSelected))
                {
                    target.Add(new LocalSelection
                    {
                        Group = item.Group,
                        Key = item.Key,
                        Value = option.Value
                    });
                }

                continue;
            }

            switch (item.FieldType)
            {
                case 1: // Entweder-oder
                    if (!string.IsNullOrWhiteSpace(item.SelectedOption))
                    {
                        target.Add(new LocalSelection
                        {
                            Group = item.Group,
                            Key = item.Key,
                            Value = item.SelectedOption
                        });
                    }
                    break;

                case 2: // Textfeld
                    if (!string.IsNullOrWhiteSpace(item.TextValue))
                    {
                        target.Add(new LocalSelection
                        {
                            Group = item.Group,
                            Key = item.Key,
                            Value = item.TextValue.Trim()
                        });
                    }
                    break;

                default: // Auswahl
                    if (item.IsSelected)
                    {
                        target.Add(new LocalSelection
                        {
                            Group = item.Group,
                            Key = item.Key,
                            Value = item.Label
                        });
                    }
                    break;
            }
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
