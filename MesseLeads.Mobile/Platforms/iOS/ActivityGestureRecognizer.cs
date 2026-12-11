using Foundation;
using MesseLeads.Mobile.Services;
using UIKit;

namespace MesseLeads.Mobile.Platforms.iOS;

/// <summary>
/// Meldet jede Beruehrung im Fenster als Bedienung, ohne sie abzufangen.
/// </summary>
/// <remarks>
/// Der Erkenner scheitert sofort wieder. So bekommen Knoepfe, Listen und
/// Eingabefelder die Beruehrung unveraendert, und keine andere Geste wartet
/// auf ihn.
/// </remarks>
public sealed class ActivityGestureRecognizer : UIGestureRecognizer
{
    public ActivityGestureRecognizer()
    {
        CancelsTouchesInView = false;
        DelaysTouchesBegan = false;
        DelaysTouchesEnded = false;
        ShouldRecognizeSimultaneously = (_, _) => true;
    }

    public override void TouchesBegan(NSSet touches, UIEvent evt)
    {
        base.TouchesBegan(touches, evt);
        UserActivityTracker.Current?.Touch();
        State = UIGestureRecognizerState.Failed;
    }
}
