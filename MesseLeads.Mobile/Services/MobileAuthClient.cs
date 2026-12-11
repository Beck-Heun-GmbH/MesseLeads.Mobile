using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

public sealed class MobileAuthClient
{
    private const string DeviceIdKey = "device_id";

    private readonly HttpClient _httpClient;
    private readonly AuthSessionService _sessionService;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ISecureStore _secureStore;
    private readonly IAppEnvironment _environment;

    public MobileAuthClient(
        HttpClient httpClient,
        AuthSessionService sessionService,
        ISecureStore secureStore,
        IAppEnvironment environment)
    {
        _httpClient = httpClient;
        _sessionService = sessionService;
        _secureStore = secureStore;
        _environment = environment;
    }

    public async Task<MobileLoginResponse> LoginAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var request = new
        {
            username,
            password,
            deviceId = await GetDeviceIdAsync(),
            deviceName = _environment.DeviceName,
            appVersion = _environment.AppVersion
        };

        return await PostLoginAsync("api/mobile/auth/login", request, cancellationToken);
    }

    /// <summary>
    /// Holt mit dem Geraete-Token ein frisches Sitzungs-Token.
    /// </summary>
    /// <remarks>
    /// Liefert dieselbe Antwort wie der Login, damit beide Wege danach durch
    /// dieselbe Verarbeitung laufen koennen.
    /// </remarks>
    public async Task<MobileLoginResponse> RefreshAsync(
        string deviceToken,
        CancellationToken cancellationToken = default)
    {
        var request = new
        {
            deviceToken,
            deviceId = await GetDeviceIdAsync(),
            deviceName = _environment.DeviceName,
            appVersion = _environment.AppVersion
        };

        return await PostLoginAsync("api/mobile/auth/refresh", request, cancellationToken);
    }

    /// <summary>
    /// Laesst fuer dieses Geraet ein langlebiges Token ausstellen.
    /// </summary>
    /// <remarks>
    /// Setzt eine gueltige Sitzung voraus, also eine Anmeldung mit Passwort,
    /// die hoechstens einen Tag her ist. Genau deshalb wird die biometrische
    /// Anmeldung in den Einstellungen eingeschaltet und nicht beim Start.
    /// </remarks>
    public async Task<MobileDeviceTokenResponse> RequestDeviceTokenAsync(
        CancellationToken cancellationToken = default)
    {
        var token = await _sessionService.GetTokenAsync();

        if (string.IsNullOrWhiteSpace(token))
        {
            return new MobileDeviceTokenResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Common_SessionExpired")
            };
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "api/mobile/auth/device-token");

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        request.Content = JsonContent.Create(new
        {
            deviceId = await GetDeviceIdAsync(),
            deviceName = _environment.DeviceName
        });

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            if (IsEndpointUnavailable(response))
            {
                return new MobileDeviceTokenResponse
                {
                    Success = false,
                    Error = LocalizationService.Current.Get("Biometric_ServerTooOld")
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                return new MobileDeviceTokenResponse
                {
                    Success = false,
                    Error = ReadServerError(
                        raw,
                        LocalizationService.Current.Format(
                            "Biometric_EnableFailedFormat",
                            (int)response.StatusCode))
                };
            }

            return JsonSerializer.Deserialize<MobileDeviceTokenResponse>(raw, JsonOptions)
                   ?? new MobileDeviceTokenResponse
                   {
                       Success = false,
                       Error = LocalizationService.Current.Get("Common_ServerResponseUnreadable")
                   };
        }
        catch (Exception ex) when (IsNetworkFailure(ex, cancellationToken))
        {
            return new MobileDeviceTokenResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Biometric_NeedsConnection")
            };
        }
        catch (JsonException)
        {
            return new MobileDeviceTokenResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Common_ServerResponseInvalid")
            };
        }
    }

    /// <summary>
    /// Zieht die Geraete-Token dieses Geraets am Server zurueck.
    /// </summary>
    /// <returns>
    /// Wahr, wenn der Server es bestaetigt hat. Falsch heisst in aller Regel
    /// nur, dass er gerade nicht erreichbar war. Lokal wird das Token trotzdem
    /// geloescht, sonst liesse sich die Biometrie ohne Netz nie abschalten.
    /// </returns>
    public async Task<bool> RevokeDeviceTokenAsync(
        CancellationToken cancellationToken = default)
    {
        var token = await _sessionService.GetTokenAsync();

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "api/mobile/auth/device-token/revoke");

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        request.Content = JsonContent.Create(new
        {
            deviceId = await GetDeviceIdAsync()
        });

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (IsNetworkFailure(ex, cancellationToken))
        {
            return false;
        }
    }

    public async Task<MobileChangePasswordResponse> ChangePasswordAsync(
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var token = await _sessionService.GetTokenAsync();

        if (string.IsNullOrWhiteSpace(token))
        {
            return new MobileChangePasswordResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Common_SessionExpired")
            };
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "api/mobile/auth/change-password");

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        request.Content = JsonContent.Create(new
        {
            newPassword
        });

        HttpResponseMessage response;
        string raw;

        try
        {
            response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            raw = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception ex) when (IsNetworkFailure(ex, cancellationToken))
        {
            // Ohne Abfangen kam hier die rohe Ausnahme der Netzwerkschicht
            // beim Benutzer an.
            return new MobileChangePasswordResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Password_NeedsConnection")
            };
        }

        using var responseScope = response;

        if (!response.IsSuccessStatusCode)
        {
            return new MobileChangePasswordResponse
            {
                Success = false,
                Error = ReadServerError(
                    raw,
                    LocalizationService.Current.Format("Password_ChangeFailedHttpFormat", (int)response.StatusCode))
            };
        }

        try
        {
            return JsonSerializer.Deserialize<MobileChangePasswordResponse>(
                       raw,
                       JsonOptions)
                   ?? new MobileChangePasswordResponse
                   {
                       Success = false,
                       Error = LocalizationService.Current.Get("Common_ServerResponseUnreadable")
                   };
        }
        catch (JsonException)
        {
            return new MobileChangePasswordResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Common_ServerResponseInvalid")
            };
        }
    }

    public async Task<bool> RevokeSessionAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/mobile/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        try
        {
            using var response = await _httpClient.SendAsync(request, timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// Gemeinsamer Weg fuer Login und Refresh.
    /// </summary>
    /// <remarks>
    /// Ein nicht erreichbarer Server kommt hier als Antwort zurueck statt als
    /// Ausnahme. Die Loginseite braucht den Unterschied zwischen "abgelehnt"
    /// und "kein Netz", um die Offline-Anmeldung ueberhaupt anbieten zu
    /// duerfen - ein falsches Passwort darf nie offline durchgehen.
    /// </remarks>
    private async Task<MobileLoginResponse> PostLoginAsync(
        string path,
        object request,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                path,
                request,
                cancellationToken);

            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            if (IsEndpointUnavailable(response))
            {
                return new MobileLoginResponse
                {
                    Success = false,
                    Error = LocalizationService.Current.Get("Biometric_ServerTooOld")
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                return new MobileLoginResponse
                {
                    Success = false,
                    Error = ReadServerError(
                        raw,
                        LocalizationService.Current.Format("Login_FailedHttpFormat", (int)response.StatusCode))
                };
            }

            return JsonSerializer.Deserialize<MobileLoginResponse>(raw, JsonOptions)
                   ?? new MobileLoginResponse
                   {
                       Success = false,
                       Error = LocalizationService.Current.Get("Common_ServerResponseUnreadable")
                   };
        }
        catch (Exception ex) when (IsNetworkFailure(ex, cancellationToken))
        {
            return new MobileLoginResponse
            {
                Success = false,
                NetworkUnavailable = true,
                Error = LocalizationService.Current.Get("Login_ServerUnreachable")
            };
        }
        catch (JsonException)
        {
            return new MobileLoginResponse
            {
                Success = false,
                Error = LocalizationService.Current.Get("Common_ServerResponseInvalid")
            };
        }
    }

    /// <summary>
    /// Den Endpunkt gibt es auf diesem Server nicht.
    /// </summary>
    /// <remarks>
    /// Ein schlichtes 404 waere die erwartete Antwort, kommt vom Portal aber
    /// nicht: Es verlangt fuer jeden Pfad ohne eigenen Endpunkt eine
    /// Windows-Anmeldung und antwortet mit 401 und "WWW-Authenticate:
    /// Negotiate". Die mobile Schnittstelle selbst fordert nie eine Anmeldung
    /// an, ihre Ablehnungen tragen diesen Kopf also nie.
    ///
    /// Ohne diese Unterscheidung las sich ein noch nicht ausgelieferter
    /// Endpunkt wie eine abgelaufene Sitzung - mit dem Ergebnis, dass das
    /// Einschalten der biometrischen Anmeldung den Benutzer abgemeldet hat.
    /// </remarks>
    private static bool IsEndpointUnavailable(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return true;
        }

        return response.StatusCode == HttpStatusCode.Unauthorized &&
               response.Headers.WwwAuthenticate.Count > 0 &&
               !SessionRejection.IsSessionRejection(response);
    }

    /// <summary>
    /// Trennt "der Server war nicht zu erreichen" von einem Abbruch durch den
    /// Aufrufer. Letzterer soll weiterhin als Ausnahme durchschlagen.
    /// </summary>
    private static bool IsNetworkFailure(Exception exception, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        return exception is HttpRequestException or TaskCanceledException
            or TimeoutException or IOException;
    }

    /// <summary>
    /// Kennung dieses Geraets, einmal gezogen und dann fest.
    /// </summary>
    /// <remarks>
    /// Der Server haengt das Geraete-Token daran. Oeffentlich, weil auch der
    /// Geraete-Login sie mitschickt.
    /// </remarks>
    public async Task<string> GetDeviceIdAsync()
    {
        var existing = await _secureStore.GetAsync(DeviceIdKey);

        if (!string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        var deviceId = Guid.NewGuid().ToString("N");

        await _secureStore.SetAsync(DeviceIdKey, deviceId);

        return deviceId;
    }

    private static string ReadServerError(
        string raw,
        string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        try
        {
            using var document = JsonDocument.Parse(raw);

            if (document.RootElement.TryGetProperty(
                    "error",
                    out var errorElement))
            {
                var error = errorElement.GetString();

                if (!string.IsNullOrWhiteSpace(error))
                {
                    return error;
                }
            }
        }
        catch (JsonException)
        {
            // Bei nicht lesbarem JSON verwenden wir den Fallback.
        }

        return fallback;
    }
}
