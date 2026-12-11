using System.Net;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Wird geworfen, wenn der Server einen authentifizierten Aufruf mit HTTP 401
/// ablehnt. Dient dem Sync als Abbruchsignal.
/// </summary>
public sealed class SessionExpiredException : Exception
{
    public SessionExpiredException()
        : base(LocalizationService.Current.Get("Common_SessionExpired"))
    {
    }
}

/// <summary>
/// Erkennt, ob der Server mit einer 401 die Sitzung ablehnt.
/// </summary>
/// <remarks>
/// Eigene Klasse, damit sowohl <see cref="SessionExpiredHandler"/> als auch
/// <see cref="MobileAuthClient"/> dieselbe Regel nutzen und sie sich ohne
/// Geraet pruefen laesst.
/// </remarks>
public static class SessionRejection
{
    /// <summary>
    /// Ob die Antwort bedeutet: Das Token gilt nicht mehr, der Benutzer muss
    /// sich neu anmelden.
    /// </summary>
    public static bool EndsSession(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Unauthorized &&
        (IsSessionRejection(response) || !IsAuthenticationChallenge(response));

    /// <summary>
    /// Die 401 kommt nicht von der mobilen Schnittstelle, sondern vom Portal,
    /// das eine Windows-Anmeldung verlangt.
    /// </summary>
    /// <remarks>
    /// Die mobile Schnittstelle fordert nie eine Anmeldung an, sie lehnt nur
    /// ab - ihre Ablehnung traegt deshalb keinen WWW-Authenticate-Kopf. Steht
    /// dort einer, war der Pfad fuer uns nie erreichbar, etwa weil der Server
    /// den Endpunkt noch nicht kennt.
    /// </remarks>
    public static bool IsAuthenticationChallenge(HttpResponseMessage response)
    {
        return response.Headers.WwwAuthenticate.Count > 0;
    }

    /// <summary>
    /// Kopf, mit dem die mobile Schnittstelle ein ungueltiges Token meldet.
    /// </summary>
    /// <remarks>
    /// Der IIS haengt "WWW-Authenticate: Negotiate" an jede 401 an, auch an die
    /// der mobilen Schnittstelle. Ohne diesen Kopf blieb eine abgelaufene oder
    /// widerrufene Sitzung deshalb unbemerkt: Jeder Sync scheiterte, und der
    /// Benutzer wurde nie zur Anmeldung geschickt. Aeltere Server senden ihn
    /// nicht; fuer sie gilt weiter <see cref="IsAuthenticationChallenge"/>.
    /// </remarks>
    public const string SessionRejectionHeader = "X-MesseLeads-Session";

    public static bool IsSessionRejection(HttpResponseMessage response)
    {
        return response.StatusCode == HttpStatusCode.Unauthorized &&
               response.Headers.TryGetValues(SessionRejectionHeader, out var values) &&
               values.Any(x => string.Equals(x.Trim(), "invalid", StringComparison.OrdinalIgnoreCase));
    }
}
