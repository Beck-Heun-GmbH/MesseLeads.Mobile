#if DEMO
namespace MesseLeads.Mobile.Services.Demo;

/// <summary>Szenenlaengen in Sekunden, erzeugt aus der Laenge der Sprecherspur.</summary>
internal static class DemoTimings
{
    public const double Pause = 1.2;

    public static readonly (string Id, double Seconds)[] Scenes =
    [
        ("intro", 15.84),
        ("sprache", 6.21),
        ("login", 20.39),
        ("messe", 11.71),
        ("start", 13.08),
        ("neuerlead", 13.85),
        ("foto", 15.16),
        ("analyse", 11.61),
        ("kontakt", 20.44),
        ("adresse", 7.51),
        ("interessen", 21.10),
        ("potenzial", 8.52),
        ("nachbearbeitung", 14.28),
        ("zusammenfassung", 11.25),
        ("fertig", 13.21),
        ("qr", 10.53),
        ("pflicht", 13.45),
        ("entwurf", 15.25),
        ("verlauf", 6.22),
        ("sync", 15.12),
        ("einstellungen", 16.73),
        ("ende", 11.49)
    ];
}
#endif
