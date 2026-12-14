#if DEMO
namespace MesseLeads.Mobile.Services.Demo;

/// <summary>
/// Haelt die Bildschirmaufnahme in gleichmaessigem Takt.
/// </summary>
/// <remarks>
/// <c>simctl io recordVideo</c> schreibt nur Bilder, wenn sich der Bildschirm
/// aendert, und laesst stehende Abschnitte in der Zeitachse weg. Dann laeuft
/// die Tonspur auseinander. Ein Pixel in der Ecke, das kaum sichtbar die
/// Farbe wechselt, erzwingt laufend neue Bilder.
/// </remarks>
internal static class DemoFrameTicker
{
    private static WindowOverlay? _overlay;

    public static void Start()
    {
        if (_overlay is not null || Application.Current?.Windows.FirstOrDefault() is not { } window)
        {
            return;
        }

        var element = new TickElement();
        _overlay = new WindowOverlay(window);
        _overlay.AddWindowElement(element);
        window.AddOverlay(_overlay);

        Application.Current.Dispatcher.StartTimer(TimeSpan.FromMilliseconds(50), () =>
        {
            element.Toggle = !element.Toggle;
            _overlay.Invalidate();
            return true;
        });
    }

    private sealed class TickElement : IWindowOverlayElement
    {
        public bool Toggle { get; set; }

        public bool Contains(Point point) => false;

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.FillColor = Toggle ? Color.FromRgba(255, 255, 255, 6) : Color.FromRgba(0, 0, 0, 6);
            canvas.FillRectangle(dirtyRect.Right - 2, dirtyRect.Bottom - 2, 2, 2);
        }
    }
}
#endif
