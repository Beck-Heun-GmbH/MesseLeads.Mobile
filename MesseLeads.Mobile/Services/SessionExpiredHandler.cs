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
/// Merkt vor, dass die Sitzung unterwegs beendet wurde, damit die Loginseite
/// den Grund nennen kann.
/// </summary>
public static class SessionExpiredNotice
{
    private static int _pending;

    public static void Raise()
    {
        Interlocked.Exchange(ref _pending, 1);
    }

    public static bool Consume()
    {
        return Interlocked.Exchange(ref _pending, 0) == 1;
    }
}

/// <summary>
/// Beendet die Sitzung, sobald der Server einen authentifizierten Aufruf mit
/// HTTP 401 ablehnt.
/// </summary>
/// <remarks>
/// Ohne diese Stelle ist ein serverseitig zurueckgezogenes oder abgelaufenes
/// Token von einem Verbindungsabbruch nicht zu unterscheiden: Der Sync zaehlt
/// Leads als fehlgeschlagen und versucht es endlos weiter, ohne dass der
/// Benutzer je zur Anmeldung geschickt wird.
///
/// Der Login selbst schickt keinen Authorization-Header. Ein falsches Passwort
/// - ebenfalls HTTP 401 - loest hier deshalb nichts aus.
/// </remarks>
public sealed class SessionExpiredHandler : DelegatingHandler
{
    private readonly IServiceProvider _services;

    private int _isHandling;

    public SessionExpiredHandler(IServiceProvider services)
    {
        _services = services;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized &&
            request.Headers.Authorization?.Parameter is { } rejectedToken)
        {
            await HandleSessionExpiredAsync(rejectedToken);
        }

        return response;
    }

    private async Task HandleSessionExpiredAsync(string rejectedToken)
    {
        var session = _services.GetRequiredService<AuthSessionService>();
        if (!string.Equals(await session.GetTokenAsync(), rejectedToken, StringComparison.Ordinal))
        {
            return;
        }

        // Ein Sync-Durchlauf setzt Dutzende Aufrufe ab; abgemeldet wird nur einmal.
        if (Interlocked.Exchange(ref _isHandling, 1) == 1)
        {
            return;
        }

        session.Logout();
        SessionExpiredNotice.Raise();

        var dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is null)
        {
            Interlocked.Exchange(ref _isHandling, 0);
            return;
        }

        dispatcher.Dispatch(async () =>
        {
            try
            {
                var navigation = _services.GetService<INavigationService>();

                if (navigation is not null)
                {
                    await navigation.GoToLoginAsync();
                }
            }
            catch (Exception)
            {
                // Schlaegt die Navigation fehl, bleibt die Abmeldung bestehen:
                // Der naechste Start landet ueber AppStartupService im Login.
            }
            finally
            {
                Interlocked.Exchange(ref _isHandling, 0);
            }
        });
    }
}
