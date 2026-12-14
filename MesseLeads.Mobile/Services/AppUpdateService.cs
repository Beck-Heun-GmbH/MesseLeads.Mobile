using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Fragt beim Server nach, welche App-Version freigegeben ist.
/// </summary>
/// <remarks>
/// Installieren kann die App ein Update unter iOS nicht selbst; das verteilt Intune.
/// Die Prüfung sorgt nur dafür, dass niemand unbemerkt mit einer alten Version auf
/// der Messe steht. Das letzte Ergebnis bleibt gespeichert, damit der Hinweis - und
/// eine Upload-Sperre unter dem Mindest-Build - auch ohne Netz gilt.
/// </remarks>
public sealed class AppUpdateService
{
    private const string CacheKey = "app_update_info";
    private const string Endpoint = "api/mobile/app/version";

    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _client;
    private readonly IPreferenceStore _preferences;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _lastCheckUtc = DateTime.MinValue;

    public AppUpdateService(HttpClient client, IPreferenceStore preferences, IAppEnvironment environment)
    {
        _client = client;
        _preferences = preferences;
        CurrentBuild = AppUpdateCheck.ParseBuild(environment.AppBuild);
        InstalledVersion = environment.AppVersion;
        Info = ReadCache();
        State = AppUpdateCheck.Evaluate(CurrentBuild, Info);
    }

    /// <summary>Feuert, wenn sich Zustand oder Hinweis geändert haben. Nicht auf dem Hauptthread.</summary>
    public event EventHandler? Changed;

    public int? CurrentBuild { get; }

    public string InstalledVersion { get; }

    public AppVersionInfo? Info { get; private set; }

    public AppUpdateState State { get; private set; }

    /// <summary>Leads gehen erst wieder raus, wenn das Update installiert ist.</summary>
    public bool BlocksUploads => State == AppUpdateState.Required;

    /// <summary>Überschrift des Hinweises auf der Startseite; null, wenn keiner nötig ist.</summary>
    public string? BannerTitle => State switch
    {
        AppUpdateState.Available => Text.Get("Update_AvailableTitle"),
        AppUpdateState.Required => Text.Get("Update_RequiredTitle"),
        _ => null
    };

    /// <summary>Erklärung zum Hinweis, samt dem Hinweistext der Verwaltung.</summary>
    public string? BannerText
    {
        get
        {
            var key = State switch
            {
                AppUpdateState.Available => "Update_AvailableTextFormat",
                AppUpdateState.Required => "Update_RequiredTextFormat",
                _ => null
            };

            if (key is null)
            {
                return null;
            }

            var text = Text.Format(key, DescribeLatest(), DescribeInstalled());
            var note = Info?.Note?.Trim();

            return string.IsNullOrEmpty(note) ? text : text + "\n\n" + note;
        }
    }

    /// <summary>Kurzer Stand für die Einstellungsseite; null, solange nichts bekannt ist.</summary>
    public string? StatusText => State switch
    {
        AppUpdateState.UpToDate => Text.Get("Update_StatusUpToDate"),
        AppUpdateState.Available => Text.Format("Update_StatusAvailableFormat", DescribeLatest()),
        AppUpdateState.Required => Text.Format("Update_StatusRequiredFormat", DescribeLatest()),
        _ => null
    };

    private static LocalizationService Text => LocalizationService.Current;

    private string DescribeLatest() =>
        string.IsNullOrWhiteSpace(Info?.LatestVersion)
            ? Text.Format("Update_BuildOnlyFormat", Info?.LatestBuild)
            : Text.Format("Update_VersionBuildFormat", Info.LatestVersion.Trim(), Info.LatestBuild);

    private string DescribeInstalled() =>
        Text.Format("Update_VersionBuildFormat", InstalledVersion, CurrentBuild);

    /// <summary>Prüft, ohne den Aufrufer warten zu lassen oder ihn zu gefährden.</summary>
    public void CheckInBackground(bool force = false)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await CheckAsync(force);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Updateprüfung fehlgeschlagen: " + ex);
            }
        });
    }

    /// <summary>
    /// Holt die freigegebene Version vom Server.
    /// </summary>
    /// <remarks>
    /// Scheitert still: ohne Netz, bei einem Server ohne diesen Endpunkt (404) oder bei
    /// einer unlesbaren Antwort bleibt das zuletzt gespeicherte Ergebnis stehen.
    /// </remarks>
    public async Task CheckAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (!force && DateTime.UtcNow - _lastCheckUtc < MinimumInterval)
            {
                return;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);

            AppVersionInfo? info;

            try
            {
                using var response = await _client.GetAsync(Endpoint, timeout.Token);

                if (!response.IsSuccessStatusCode)
                {
                    return;
                }

                info = await response.Content.ReadFromJsonAsync<AppVersionInfo>(JsonOptions, timeout.Token);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                                           or OperationCanceledException or NotSupportedException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }

                Debug.WriteLine("Updateprüfung: Server nicht erreichbar oder Antwort unlesbar: " + ex.Message);
                return;
            }

            _lastCheckUtc = DateTime.UtcNow;
            Apply(info ?? new AppVersionInfo());
        }
        finally
        {
            _gate.Release();
        }
    }

    private void Apply(AppVersionInfo info)
    {
        var previousState = State;
        var previousInfo = Info;

        Info = info;
        State = AppUpdateCheck.Evaluate(CurrentBuild, info);
        _preferences.SetString(CacheKey, JsonSerializer.Serialize(info));

        if (State != previousState
            || previousInfo?.LatestVersion != info.LatestVersion
            || previousInfo?.LatestBuild != info.LatestBuild
            || previousInfo?.Note != info.Note)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private AppVersionInfo? ReadCache()
    {
        var json = _preferences.GetString(CacheKey);

        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AppVersionInfo>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
