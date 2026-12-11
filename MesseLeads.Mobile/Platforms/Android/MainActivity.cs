using Android.App;
using Android.Content.PM;
using Android.Views;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges =
        ConfigChanges.ScreenSize |
        ConfigChanges.Orientation |
        ConfigChanges.UiMode |
        ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize |
        ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <summary>
    /// Jede Beruehrung zaehlt als Bedienung, bevor die Seite sie bekommt.
    /// </summary>
    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e?.Action == MotionEventActions.Down)
        {
            UserActivityTracker.Current?.Touch();
        }

        return base.DispatchTouchEvent(e);
    }
}
