using System.Diagnostics;
using MesseLeads.Mobile.Localization;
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
            LocalizationService.Current.Get("Privacy_Title"),
            LocalizationService.Current.Format("Privacy_OpenFailedFormat", PolicyUri),
            "OK");
    }
}
