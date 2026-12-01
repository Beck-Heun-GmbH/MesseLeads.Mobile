using System.Diagnostics;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;

namespace MesseLeads.Mobile.Services;

public static class PrivacyPolicyLauncher
{
    public static Uri PolicyUri { get; } = new("https://ml.beck-heun.de:8888/Privacy");

    public static async Task OpenAsync(Page page)
    {
        try
        {
            if (await Browser.Default.OpenAsync(PolicyUri, BrowserLaunchMode.SystemPreferred))
            {
                return;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Datenschutzerklärung konnte nicht geöffnet werden: {ex}");
        }

        await page.DisplayAlertAsync(
            "Datenschutzerklärung",
            $"Die Datenschutzerklärung konnte nicht geöffnet werden. Bitte prüfe deine Internetverbindung. " +
            $"Du erreichst sie unter {PolicyUri}. Für Datenschutz- und Löschanfragen: info@beck-heun.de.",
            "OK");
    }
}
