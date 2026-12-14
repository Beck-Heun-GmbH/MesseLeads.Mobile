namespace MesseLeads.Mobile.Models;

/// <summary>Was die Updateprüfung ergeben hat.</summary>
public enum AppUpdateState
{
    /// <summary>Nichts bekannt: Server nie erreicht, nichts gepflegt oder eigener Build unlesbar.</summary>
    Unknown,

    UpToDate,

    /// <summary>Ein neuerer Build ist freigegeben; diese Version darf weiterarbeiten.</summary>
    Available,

    /// <summary>Unter dem Mindest-Build: Hinweis bleibt stehen, Uploads ruhen.</summary>
    Required
}

/// <summary>Antwort von <c>api/mobile/app/version</c>.</summary>
public sealed class AppVersionInfo
{
    public string? LatestVersion { get; set; }

    public int? LatestBuild { get; set; }

    public int? MinimumBuild { get; set; }

    public string? Note { get; set; }
}

public static class AppUpdateCheck
{
    /// <summary>
    /// Vergleicht den eigenen Build mit der freigegebenen Version.
    /// </summary>
    /// <remarks>
    /// Verglichen wird nur die Buildnummer (CFBundleVersion bzw. versionCode). Sie steigt
    /// mit jeder Einreichung, die Anzeigeversion nicht unbedingt. Ein Build über dem
    /// freigegebenen - etwa ein Testbuild aus Visual Studio - gilt als aktuell.
    /// </remarks>
    public static AppUpdateState Evaluate(int? currentBuild, AppVersionInfo? info)
    {
        if (currentBuild is not { } current || info?.LatestBuild is not { } latest)
        {
            return AppUpdateState.Unknown;
        }

        if (info.MinimumBuild is { } minimum && current < minimum)
        {
            return AppUpdateState.Required;
        }

        return current < latest ? AppUpdateState.Available : AppUpdateState.UpToDate;
    }

    /// <summary>Liest die Buildnummer der App; null, wenn sie keine Zahl ist.</summary>
    public static int? ParseBuild(string? build) =>
        int.TryParse(build?.Trim(), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
}
