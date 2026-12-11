using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.ViewModels;
using ZXing.Net.Maui;

namespace MesseLeads.Mobile.Controls.Wizard;

public partial class QrScanStepView : ContentView
{
    /// <summary>
    /// So lange wird schnell gesucht, bevor auf den gruendlichen Durchlauf
    /// umgeschaltet wird.
    /// </summary>
    private static readonly TimeSpan ThoroughSearchDelay = TimeSpan.FromSeconds(4);

    private const int PreferredFrameWidth = 1280;
    private const int MaximumFrameWidth = 1920;

    /// <summary>
    /// Seitenverhaeltnis der Vorschau, hochkant (Breite zu Hoehe 3:4).
    /// </summary>
    /// <remarks>
    /// ZXing zeigt das Kamerabild formatfuellend und schneidet ab, was nicht in
    /// den Kasten passt. Das Bild kommt als 16:9 und steht hochkant, also rund
    /// 9:16. In einem breiten, flachen Kasten blieb davon etwa ein Drittel der
    /// Bildhoehe sichtbar - man sah einen Streifen und konnte nicht beurteilen,
    /// ob der Code im ausgewerteten Bereich lag. Bei 3:4 sind es rund drei
    /// Viertel. Ganz ohne Beschnitt muesste der Kasten fast doppelt so hoch wie
    /// breit sein und damit den Schritt sprengen.
    /// </remarks>
    private const double PreviewAspectRatio = 4d / 3d;

    /// <summary>
    /// Breitendeckel. Breiter macht die Vorschau nicht nuetzlicher, nur
    /// flacher - und auf dem Tablet damit wieder zum Streifen.
    /// </summary>
    private const double MaximumPreviewWidth = 430d;

    private const double MinimumPreviewHeight = 320d;
    private const double MaximumPreviewHeight = 600d;

    /// <summary>Anteil der Vorschauseite, den die Zielhilfe einnimmt.</summary>
    private const double TargetFrameShare = 0.72d;

    /// <summary>
    /// Bewusst eine einzige, wiederverwendete Instanz: ZXing vergleicht den
    /// Auswaehler per Referenz und baut die Capture-Session neu auf, sobald sie
    /// sich aendert. Beim Umschalten auf die gruendliche Suche wuerde die Kamera
    /// sonst mitten im Scan neu starten - und die Leuchte dabei ausgehen.
    /// </summary>
    private static readonly CameraResolutionSelectorDelegate ResolutionSelector = SelectScanResolution;

    private int _isHandlingScan;
    private bool _thoroughSearchEnabled;
    private IDispatcherTimer? _thoroughSearchTimer;
    private Window? _window;

    public QrScanStepView()
    {
        InitializeComponent();
        ApplyReaderOptions(thorough: false);
    }

    /// <summary>
    /// Setzt die Leseoptionen. Der erste Durchlauf ist auf Tempo ausgelegt:
    /// viele Bilder pro Sekunde treffen haeufiger ein scharfes als wenige
    /// gruendlich durchsuchte. Bringt das ueber mehrere Sekunden nichts, wird
    /// auf die gruendliche Suche umgestellt.
    /// </summary>
    private void ApplyReaderOptions(bool thorough)
    {
        _thoroughSearchEnabled = thorough;

        CameraView.Options = new BarcodeReaderOptions
        {
            // Messeausweise tragen nicht nur QR-Codes. Data Matrix und Aztec
            // nutzen dieselbe 2D-Erkennung und kosten daher wenig zusaetzlich.
            Formats = BarcodeFormat.QrCode | BarcodeFormat.DataMatrix | BarcodeFormat.Aztec,
            AutoRotate = true,
            Multiple = false,

            TryHarder = thorough,

            // Helle Codes auf dunklem Grund. Der zusaetzliche Durchlauf lohnt
            // sich erst, wenn der schnelle Weg nichts gefunden hat.
            TryInverted = thorough,

            DelayBetweenAnalyzingFrames = thorough ? 150 : 75,
            InitialDelayBeforeAnalyzingFrames = 150,

            CameraResolutionSelector = ResolutionSelector
        };
    }

    /// <summary>
    /// Waehlt die Aufloesung fuer die Bildauswertung. Ohne eigene Wahl greift
    /// die Vorgabe des Pakets, und die ist fuer eine dichte vCard - QR-Version
    /// 10 und darueber - zu grob: der Code ist dann schlicht nicht dekodierbar.
    /// Mehr als Full HD bringt dagegen nichts und kostet pro Bild Zeit.
    /// </summary>
    private static CameraResolution SelectScanResolution(IReadOnlyList<CameraResolution> available)
    {
        if (available.Count == 0)
        {
            return new CameraResolution();
        }

        var ordered = available
            .OrderBy(resolution => resolution.Width)
            .ThenBy(resolution => resolution.Height)
            .ToList();

        foreach (var resolution in ordered)
        {
            if (resolution.Width >= PreferredFrameWidth && resolution.Width <= MaximumFrameWidth)
            {
                return resolution;
            }
        }

        // Nichts im Zielbereich: die groesste Aufloesung unterhalb der
        // Obergrenze, sonst die kleinste ueberhaupt verfuegbare.
        for (var index = ordered.Count - 1; index >= 0; index--)
        {
            if (ordered[index].Width <= MaximumFrameWidth)
            {
                return ordered[index];
            }
        }

        return ordered[0];
    }

    private async void OnLoaded(object? sender, EventArgs e)
    {
        if (BindingContext is not LeadWizardViewModel viewModel)
        {
            return;
        }

        AttachWindowEvents();

        // Ohne diese Pruefung baut der Assistent auf einem Geraet ohne Kamera
        // eine Ansicht auf, die nie ein Bild liefert.
        if (!BarcodeScanning.IsSupported)
        {
            viewModel.SetQrScanSupport(false);
            return;
        }

        viewModel.SetQrScanSupport(true);
        ApplyReaderOptions(thorough: false);
        viewModel.SetQrThoroughSearch(false);

        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<Permissions.Camera>();
            }

            viewModel.SetQrPermissionState(status == PermissionStatus.Granted);

            if (status == PermissionStatus.Granted)
            {
                StartThoroughSearchTimer();
            }
        }
        catch (Exception ex)
        {
            viewModel.SetQrPermissionState(false);
            await Shell.Current.DisplayAlertAsync(
                LocalizationService.Current.Get("Qr_CameraUnavailableTitle"),
                LocalizationService.Current.Format("Qr_CameraUnavailableFormat", ex.Message),
                "OK");
        }
        finally
        {
            // Die Ansicht wird zwischen den Schritten wiederverwendet. Wurde
            // die Erkennung beim Verlassen direkt abgeschaltet, meldet das
            // ViewModel beim naechsten Aufruf keinen neuen Wert mehr - das
            // Kamerabild bliebe schwarz.
            SyncDetectionWithViewModel(viewModel);
        }
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        StopThoroughSearchTimer();
        DetachWindowEvents();

        CameraView.IsDetecting = false;
        CameraView.IsTorchOn = false;
        Interlocked.Exchange(ref _isHandlingScan, 0);
    }

    /// <summary>
    /// Legt Vorschau und Zielhilfe auf die Breite des Geraets aus. Feste
    /// Pixelmasse passten auf Telefon und Tablet nie gleichzeitig.
    /// </summary>
    private void OnPreviewHostSizeChanged(object? sender, EventArgs e)
    {
        var available = PreviewHost.Width;

        if (available <= 0)
        {
            return;
        }

        var width = Math.Min(available, MaximumPreviewWidth);
        var height = Math.Clamp(
            width * PreviewAspectRatio,
            MinimumPreviewHeight,
            MaximumPreviewHeight);

        // Ohne diesen Vergleich loest das Setzen der Masse die naechste
        // Groessenaenderung aus und die Zuweisung laeuft im Kreis.
        if (Math.Abs(PreviewFrame.WidthRequest - width) > 0.5d ||
            Math.Abs(PreviewFrame.HeightRequest - height) > 0.5d)
        {
            PreviewFrame.WidthRequest = width;
            PreviewFrame.HeightRequest = height;
        }

        var frameSize = Math.Min(width, height) * TargetFrameShare;

        if (Math.Abs(TargetFrame.WidthRequest - frameSize) > 0.5d)
        {
            TargetFrame.WidthRequest = frameSize;
            TargetFrame.HeightRequest = frameSize;
        }
    }

    /// <summary>
    /// Stellt auf die getippte Stelle scharf. Bewusst nicht ueber
    /// <c>AutoFocus()</c>: das setzt den Messpunkt auf (0,0) und damit auf eine
    /// Bildecke, nicht auf den Code.
    /// </summary>
    private void OnPreviewTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            var position = e.GetPosition(CameraView);

            if (position is { } point && CameraView.Width > 0 && CameraView.Height > 0)
            {
                CameraView.Focus(new Point(
                    Math.Clamp(point.X / CameraView.Width, 0d, 1d),
                    Math.Clamp(point.Y / CameraView.Height, 0d, 1d)));

                return;
            }

            CameraView.Focus(new Point(0.5d, 0.5d));
        }
        catch (Exception)
        {
            // Nicht jede Kamera laesst sich manuell scharfstellen. Das ist eine
            // Hilfe, kein Teil des Scans.
        }
    }

    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var value = e.Results?.FirstOrDefault()?.Value;

        if (string.IsNullOrWhiteSpace(value) ||
            Interlocked.Exchange(ref _isHandlingScan, 1) == 1)
        {
            return;
        }

        // Das Ereignis kommt vom Analyse-Thread. Kamera und ViewModel werden
        // deshalb erst auf dem UI-Thread angefasst. Das Abschalten der
        // Erkennung uebernimmt das ViewModel ueber die Bindung, damit es dafuer
        // nur einen Besitzer gibt.
        Dispatcher.Dispatch(async () =>
        {
            try
            {
                StopThoroughSearchTimer();

                if (BindingContext is LeadWizardViewModel viewModel)
                {
                    await viewModel.AcceptQrCodeAsync(value);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _isHandlingScan, 0);
            }
        });
    }

    private void StartThoroughSearchTimer()
    {
        StopThoroughSearchTimer();

        var timer = Dispatcher.CreateTimer();
        timer.Interval = ThoroughSearchDelay;
        timer.IsRepeating = false;
        timer.Tick += OnThoroughSearchTick;
        timer.Start();

        _thoroughSearchTimer = timer;
    }

    private void StopThoroughSearchTimer()
    {
        if (_thoroughSearchTimer is null)
        {
            return;
        }

        _thoroughSearchTimer.Tick -= OnThoroughSearchTick;
        _thoroughSearchTimer.Stop();
        _thoroughSearchTimer = null;
    }

    private void OnThoroughSearchTick(object? sender, EventArgs e)
    {
        StopThoroughSearchTimer();

        if (_thoroughSearchEnabled || BindingContext is not LeadWizardViewModel viewModel)
        {
            return;
        }

        if (!viewModel.IsQrScannerActive)
        {
            return;
        }

        ApplyReaderOptions(thorough: true);
        viewModel.SetQrThoroughSearch(true);
    }

    private void AttachWindowEvents()
    {
        DetachWindowEvents();

        _window = Application.Current?.Windows.FirstOrDefault();

        if (_window is null)
        {
            return;
        }

        _window.Stopped += OnWindowStopped;
        _window.Resumed += OnWindowResumed;
    }

    private void DetachWindowEvents()
    {
        if (_window is null)
        {
            return;
        }

        _window.Stopped -= OnWindowStopped;
        _window.Resumed -= OnWindowResumed;
        _window = null;
    }

    /// <summary>
    /// Wechselt die App in den Hintergrund, laeuft die Kamera sonst weiter und
    /// zieht am Messetag unnoetig Akku.
    /// </summary>
    private void OnWindowStopped(object? sender, EventArgs e)
    {
        StopThoroughSearchTimer();
        CameraView.IsDetecting = false;
        CameraView.IsTorchOn = false;
    }

    private void OnWindowResumed(object? sender, EventArgs e)
    {
        if (BindingContext is not LeadWizardViewModel viewModel || !viewModel.IsQrScannerActive)
        {
            return;
        }

        ApplyReaderOptions(thorough: false);
        viewModel.SetQrThoroughSearch(false);
        SyncDetectionWithViewModel(viewModel);
        StartThoroughSearchTimer();
    }

    private void SyncDetectionWithViewModel(LeadWizardViewModel viewModel)
    {
        CameraView.IsDetecting = viewModel.IsQrScannerActive;
        CameraView.IsTorchOn = viewModel.IsQrTorchOn;
    }
}
