#if DEMO
namespace MesseLeads.Mobile.Services.Demo;

/// <summary>
/// Texterkennung fuer das Erklaervideo.
/// </summary>
/// <remarks>
/// Versucht die echte Texterkennung. Scheitert sie im Simulator, liefert sie
/// den Text der erfundenen Demo-Visitenkarte, damit die Tour weiterlaeuft.
/// </remarks>
public sealed class DemoVisionService : ILocalVisionService
{
    private const string CardText =
        "NORDLICHT AKUSTIK GmbH\nRaumakustik für Büro und Industrie\nLena Musterfrau\nLeiterin Einkauf\n" +
        "Hafenstraße 12 · 24103 Kiel\nTel. +49 431 555 0123\nMobil +49 151 555 0177\n" +
        "lena.musterfrau@nordlicht-akustik.example\nwww.nordlicht-akustik.example";

    private readonly ILocalVisionService? _inner;

    public DemoVisionService()
    {
#if IOS
        _inner = new AppleVisionService();
#endif
    }

    public async Task<string> ReadBusinessCardAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        try
        {
            if (_inner is not null)
            {
                var text = await _inner.ReadBusinessCardAsync(imagePath, cancellationToken);

                if (text.Contains("Musterfrau", StringComparison.OrdinalIgnoreCase))
                {
                    return text;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Demo-Texterkennung: " + ex.Message);
        }

        await Task.Delay(1200, cancellationToken);
        return CardText;
    }
}
#endif
