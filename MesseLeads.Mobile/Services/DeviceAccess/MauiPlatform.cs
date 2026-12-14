namespace MesseLeads.Mobile.Services.DeviceAccess;

/// <summary>Schluesselbund bzw. Keystore ueber MAUI.</summary>
public sealed class MauiSecureStore : ISecureStore
{
    public Task<string?> GetAsync(string key) => SecureStorage.Default.GetAsync(key);

    public Task SetAsync(string key, string value) => SecureStorage.Default.SetAsync(key, value);

    public bool Remove(string key) => SecureStorage.Default.Remove(key);
}

public sealed class MauiPreferenceStore : IPreferenceStore
{
    public string? GetString(string key) => Preferences.Default.Get<string?>(key, null);

    public void SetString(string key, string? value) => Preferences.Default.Set(key, value);

    public bool GetBool(string key, bool defaultValue) => Preferences.Default.Get(key, defaultValue);

    public void SetBool(string key, bool value) => Preferences.Default.Set(key, value);
}

public sealed class MauiAppPaths : IAppPaths
{
    public string DataDirectory => FileSystem.AppDataDirectory;
}

public sealed class MauiNetworkState : INetworkState
{
    /// <remarks>
    /// Grundsaetzlich auf dem Hauptthread: Ein Synchronisationslauf steckt
    /// zu diesem Zeitpunkt im Hintergrund, und die Plattformimplementierung
    /// greift unter iOS auf Systemdienste zu, die von dort nicht angesprochen
    /// werden duerfen. Ein Fehlgriff endet nicht in einer Ausnahme, die man
    /// auffangen koennte, sondern beendet den Prozess.
    /// </remarks>
    public Task<bool> HasInternetAsync() =>
        MainThread.IsMainThread
            ? Task.FromResult(Read())
            : MainThread.InvokeOnMainThreadAsync(Read);

    private static bool Read()
    {
        try
        {
            return Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
        }
        catch (Exception)
        {
            return true;
        }
    }
}

public sealed class MauiAppEnvironment : IAppEnvironment
{
    public string DeviceName => DeviceInfo.Name;

    public string AppVersion => AppInfo.VersionString;

    public string AppBuild => AppInfo.BuildString;
}
