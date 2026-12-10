using System.Collections.Concurrent;
using System.Net;
using System.Text;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Tests.Fakes;

public sealed class FakeSecureStore : ISecureStore
{
    public ConcurrentDictionary<string, string> Values { get; } = new();

    public Task<string?> GetAsync(string key) =>
        Task.FromResult(Values.TryGetValue(key, out var value) ? value : null);

    public Task SetAsync(string key, string value)
    {
        Values[key] = value;
        return Task.CompletedTask;
    }

    public bool Remove(string key) => Values.TryRemove(key, out _);
}

public sealed class FakePreferenceStore : IPreferenceStore
{
    private readonly ConcurrentDictionary<string, object?> _values = new();

    public string? GetString(string key) => _values.TryGetValue(key, out var v) ? v as string : null;

    public void SetString(string key, string? value) => _values[key] = value;

    public bool GetBool(string key, bool defaultValue) =>
        _values.TryGetValue(key, out var v) && v is bool b ? b : defaultValue;

    public void SetBool(string key, bool value) => _values[key] = value;
}

public sealed class FakeAppPaths(string dataDirectory) : IAppPaths
{
    public string DataDirectory { get; } = dataDirectory;
}

public sealed class FakeNetworkState : INetworkState
{
    public bool HasInternet { get; set; } = true;

    public Task<bool> HasInternetAsync() => Task.FromResult(HasInternet);
}

public sealed class FakeAppEnvironment : IAppEnvironment
{
    public string DeviceName => "Testgeraet";

    public string AppVersion => "0.0.0";
}

public sealed class FakeBiometricService : IBiometricService
{
    public BiometricAvailability Availability { get; set; } = BiometricAvailability.Available;

    public bool Succeeds { get; set; } = true;

    public Task<BiometricAvailability> GetAvailabilityAsync() => Task.FromResult(Availability);

    public Task<BiometricMethod> GetMethodAsync() => Task.FromResult(default(BiometricMethod));

    public Task<bool> AuthenticateAsync(string reason, CancellationToken cancellationToken = default) =>
        Task.FromResult(Succeeds);
}

/// <summary>
/// Server-Attrappe: beantwortet jede Anfrage ueber eine Funktion je Pfad und
/// merkt sich, was ankam.
/// </summary>
public sealed class FakeServer : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Func<HttpRequestMessage, Task<HttpResponseMessage>>> _routes = new();

    public ConcurrentQueue<string> Requests { get; } = new();

    public void On(string path, Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) =>
        _routes[path] = respond;

    public void On(string path, Func<HttpResponseMessage> respond) =>
        _routes[path] = _ => Task.FromResult(respond());

    public int Count(string path) => Requests.Count(x => x == path);

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>So lehnt die mobile Schnittstelle ein Token ab, hinter dem IIS.</summary>
    public static HttpResponseMessage SessionRejected()
    {
        var response = Json("""{"error":"Sitzung abgelaufen"}""", HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ParseAdd("Negotiate");
        response.Headers.Add(SessionRejection.SessionRejectionHeader, "invalid");
        return response;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimStart('/');
        Requests.Enqueue(path);

        if (!_routes.TryGetValue(path, out var respond))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        return await respond(request);
    }
}
