using System.ComponentModel;
using MesseLeads.Mobile.ViewModels;
using Microsoft.Maui.Layouts;

namespace MesseLeads.Mobile.Controls.Wizard;

/// <summary>
/// Zuschnittansicht fuer das Visitenkartenfoto: ein roter Rahmen, der sich
/// direkt im Bild verschieben und an den Ecken aufziehen laesst.
/// </summary>
/// <remarks>
/// Die Auswahlflaeche (<c>CropSurface</c>) wird auf genau die Flaeche gesetzt,
/// die das Foto im Rahmen einnimmt. Der Grund: Gezogen wird in Anteilen der
/// Flaeche, <c>CropAsync</c> schneidet in Anteilen des Bildes. Fuellte die
/// Flaeche den ganzen Rahmen, laegen zwischen beiden die Balken, die ein
/// eingepasstes Bild frei laesst - der Rahmen zeigte dann einen anderen
/// Ausschnitt an als den, der geschnitten wird. Sind Flaeche und Bild
/// deckungsgleich, entfaellt die Umrechnung ganz.
///
/// Rahmen und Griffe werden in Pixeln positioniert statt ueber anteilige
/// LayoutBounds: Die Griffe haben eine feste Groesse und sitzen mittig auf den
/// Ecken, das laesst sich anteilig nicht ausdruecken.
/// </remarks>
public partial class CropImageStepView : ContentView
{
    /// <summary>Kantenlaenge der Eckgriffe. Gross genug zum Treffen mit dem Finger.</summary>
    private const double HandleSize = 38d;

    /// <summary>Kleinster Ausschnitt, passend zu MinCropFraction im Bilddienst.</summary>
    private const double MinFraction = 0.05d;

    private LeadWizardViewModel? _viewModel;

    private double _startLeft;
    private double _startTop;
    private double _startRight;
    private double _startBottom;

    private bool _hasPanOrigin;
    private double _panOriginX;
    private double _panOriginY;

    public CropImageStepView()
    {
        InitializeComponent();

        CropViewport.SizeChanged += (_, _) => UpdateSurfaceSize();
        CropSurface.SizeChanged += (_, _) => UpdateCropVisuals();
    }

    private enum DragTarget
    {
        Move,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = BindingContext as LeadWizardViewModel;

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateSurfaceSize();
        UpdateCropVisuals();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Leerer Name heisst laut INotifyPropertyChanged "alles hat sich geaendert".
        switch (e.PropertyName)
        {
            case null:
            case "":
            case nameof(LeadWizardViewModel.CropImageAspectRatio):
                UpdateSurfaceSize();
                UpdateCropVisuals();
                break;

            case nameof(LeadWizardViewModel.CropLeft):
            case nameof(LeadWizardViewModel.CropTop):
            case nameof(LeadWizardViewModel.CropRight):
            case nameof(LeadWizardViewModel.CropBottom):
                UpdateCropVisuals();
                break;
        }
    }

    private void OnMovePanUpdated(object? sender, PanUpdatedEventArgs e) =>
        HandlePan(e, DragTarget.Move);

    private void OnTopLeftPanUpdated(object? sender, PanUpdatedEventArgs e) =>
        HandlePan(e, DragTarget.TopLeft);

    private void OnTopRightPanUpdated(object? sender, PanUpdatedEventArgs e) =>
        HandlePan(e, DragTarget.TopRight);

    private void OnBottomLeftPanUpdated(object? sender, PanUpdatedEventArgs e) =>
        HandlePan(e, DragTarget.BottomLeft);

    private void OnBottomRightPanUpdated(object? sender, PanUpdatedEventArgs e) =>
        HandlePan(e, DragTarget.BottomRight);

    private void HandlePan(PanUpdatedEventArgs e, DragTarget target)
    {
        if (_viewModel is null)
        {
            return;
        }

        var surfaceWidth = CropSurface.Width;
        var surfaceHeight = CropSurface.Height;

        if (surfaceWidth <= 0 || surfaceHeight <= 0)
        {
            return;
        }

        if (e.StatusType != GestureStatus.Running)
        {
            // Started, Completed und Canceled beenden jeweils die laufende
            // Messung. Der Ausgangszustand wird erst beim ersten Running
            // genommen - Started wird auf iOS nicht in jedem Fall gemeldet.
            _hasPanOrigin = false;
            return;
        }

        if (!_hasPanOrigin)
        {
            // iOS erkennt eine Zieh-Geste erst nach rund zehn Punkten
            // Bewegung, meldet diese Strecke im ersten Ereignis aber bereits
            // mit. Wuerde sie als Bewegung zaehlen, spraenge der Rahmen beim
            // Anfassen. Deshalb gilt das erste Ereignis als Nullpunkt.
            _startLeft = _viewModel.CropLeft;
            _startTop = _viewModel.CropTop;
            _startRight = _viewModel.CropRight;
            _startBottom = _viewModel.CropBottom;

            _panOriginX = e.TotalX;
            _panOriginY = e.TotalY;
            _hasPanOrigin = true;
            return;
        }

        // TotalX/TotalY zaehlen vom Beginn der Geste an, nicht vom letzten
        // Ereignis. Deshalb immer auf den gemerkten Ausgangszustand rechnen -
        // sonst summiert sich die Bewegung auf.
        var deltaX = (e.TotalX - _panOriginX) / surfaceWidth;
        var deltaY = (e.TotalY - _panOriginY) / surfaceHeight;

        var left = _startLeft;
        var top = _startTop;
        var right = _startRight;
        var bottom = _startBottom;

        switch (target)
        {
            case DragTarget.Move:
                var width = right - left;
                var height = bottom - top;

                left = Math.Clamp(left + deltaX, 0d, 1d - width);
                top = Math.Clamp(top + deltaY, 0d, 1d - height);
                right = left + width;
                bottom = top + height;
                break;

            case DragTarget.TopLeft:
                left = Math.Clamp(left + deltaX, 0d, right - MinFraction);
                top = Math.Clamp(top + deltaY, 0d, bottom - MinFraction);
                break;

            case DragTarget.TopRight:
                right = Math.Clamp(right + deltaX, left + MinFraction, 1d);
                top = Math.Clamp(top + deltaY, 0d, bottom - MinFraction);
                break;

            case DragTarget.BottomLeft:
                left = Math.Clamp(left + deltaX, 0d, right - MinFraction);
                bottom = Math.Clamp(bottom + deltaY, top + MinFraction, 1d);
                break;

            case DragTarget.BottomRight:
                right = Math.Clamp(right + deltaX, left + MinFraction, 1d);
                bottom = Math.Clamp(bottom + deltaY, top + MinFraction, 1d);
                break;
        }

        _viewModel.CropLeft = left;
        _viewModel.CropTop = top;
        _viewModel.CropRight = right;
        _viewModel.CropBottom = bottom;
    }

    private void UpdateSurfaceSize()
    {
        var viewportWidth = CropViewport.Width;
        var viewportHeight = CropViewport.Height;

        if (viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        var ratio = _viewModel?.CropImageAspectRatio ?? 0d;
        double width;
        double height;

        if (double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio <= 0)
        {
            // Ohne bekanntes Seitenverhaeltnis liegt der Ausschnitt daneben,
            // das Bild bleibt aber unverzerrt.
            width = viewportWidth;
            height = viewportHeight;
        }
        else
        {
            // Dieselbe Rechnung, die AspectFit anstellt: Die Kante, die zuerst
            // anstoesst, bestimmt die Groesse.
            width = viewportWidth;
            height = width / ratio;

            if (height > viewportHeight)
            {
                height = viewportHeight;
                width = height * ratio;
            }
        }

        // Ohne diesen Vergleich stiesse das Setzen der Groesse ein weiteres
        // SizeChanged an.
        if (Math.Abs(CropSurface.WidthRequest - width) < 0.5d &&
            Math.Abs(CropSurface.HeightRequest - height) < 0.5d)
        {
            return;
        }

        CropSurface.WidthRequest = width;
        CropSurface.HeightRequest = height;
    }

    private void UpdateCropVisuals()
    {
        if (_viewModel is null)
        {
            return;
        }

        var surfaceWidth = CropSurface.Width;
        var surfaceHeight = CropSurface.Height;

        if (surfaceWidth <= 0 || surfaceHeight <= 0)
        {
            return;
        }

        var left = _viewModel.CropLeft;
        var top = _viewModel.CropTop;
        var right = _viewModel.CropRight;
        var bottom = _viewModel.CropBottom;

        if (right < left)
        {
            (left, right) = (right, left);
        }

        if (bottom < top)
        {
            (top, bottom) = (bottom, top);
        }

        var x = left * surfaceWidth;
        var y = top * surfaceHeight;
        var width = (right - left) * surfaceWidth;
        var height = (bottom - top) * surfaceHeight;

        SetBounds(CropFrame, new Rect(x, y, width, height));
        SetBounds(MoveArea, new Rect(x, y, width, height));

        PlaceHandle(HandleTopLeft, x, y);
        PlaceHandle(HandleTopRight, x + width, y);
        PlaceHandle(HandleBottomLeft, x, y + height);
        PlaceHandle(HandleBottomRight, x + width, y + height);
    }

    private static void PlaceHandle(View handle, double centerX, double centerY)
    {
        SetBounds(
            handle,
            new Rect(
                centerX - HandleSize / 2d,
                centerY - HandleSize / 2d,
                HandleSize,
                HandleSize));
    }

    private static void SetBounds(View view, Rect bounds)
    {
        AbsoluteLayout.SetLayoutFlags(view, AbsoluteLayoutFlags.None);
        AbsoluteLayout.SetLayoutBounds(view, bounds);
    }
}
