namespace MesseLeads.Mobile.Models;

/// <summary>
/// Wie lange ein gescheiterter Lead vor dem naechsten automatischen Versuch
/// liegen bleibt.
/// </summary>
/// <remarks>
/// Ohne Wartezeit nimmt jeder automatische Lauf denselben Lead erneut mit und
/// scheitert an derselben Serverantwort. Das treibt den Zaehler hoch, kostet
/// auf der Messe Akku und Funkzeit und bringt niemanden weiter.
///
/// Die Staffel ist bewusst kurz gehalten: Die meisten Fehler auf einer Messe
/// sind Verbindungsaussetzer, die binnen Minuten vorbei sind. Erst wer
/// mehrfach scheitert, wartet laenger - dann liegt es vermutlich an den
/// Daten und es braucht ohnehin jemanden, der hinschaut.
///
/// Fuer den Benutzer gilt sie nicht: "Jetzt synchronisieren" und "Erneut
/// versuchen" gehen immer sofort raus.
/// </remarks>
public static class SyncBackoff
{
    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromHours(1),
        TimeSpan.FromHours(4)
    ];

    public static TimeSpan GetDelay(int retryCount)
    {
        if (retryCount <= 1)
        {
            return Delays[0];
        }

        var index = Math.Min(retryCount - 1, Delays.Length - 1);

        return Delays[index];
    }

    public static DateTime GetNextRetryUtc(int retryCount, DateTime nowUtc)
    {
        return nowUtc.Add(GetDelay(retryCount));
    }

    /// <summary>
    /// Ob ein automatischer Lauf diesen Lead jetzt mitnehmen darf.
    /// </summary>
    public static bool IsDue(DateTime? nextRetryUtc, DateTime nowUtc)
    {
        return nextRetryUtc is null || nextRetryUtc.Value <= nowUtc;
    }
}
