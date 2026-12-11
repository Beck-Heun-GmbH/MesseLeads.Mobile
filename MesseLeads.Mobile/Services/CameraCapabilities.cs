namespace MesseLeads.Mobile.Services;

/// <summary>
/// Eigenschaften der Geraetekamera, die MAUI selbst nicht meldet.
/// </summary>
public static class CameraCapabilities
{
    /// <summary>
    /// Ob die rueckwaertige Kamera eine zuschaltbare Leuchte hat.
    /// </summary>
    /// <remarks>
    /// iPads haben in aller Regel keine. ZXing prueft intern auf
    /// <c>HasTorch</c> und tut sonst still nichts - eine Schaltflaeche dafuer
    /// waere also ein Knopf, der nachweislich nichts bewirkt. Der Assistent
    /// blendet sie deshalb aus, statt sie wirkungslos anzubieten.
    /// </remarks>
    public static bool HasTorch
    {
        get
        {
            try
            {
#if IOS || MACCATALYST
                var device = AVFoundation.AVCaptureDevice.GetDefaultDevice(
                    AVFoundation.AVMediaTypes.Video);

                return device?.HasTorch == true;
#elif ANDROID
                return Android.App.Application.Context.PackageManager?.HasSystemFeature(
                    Android.Content.PM.PackageManager.FeatureCameraFlash) == true;
#else
                return false;
#endif
            }
            catch (Exception)
            {
                // Eine nicht beantwortbare Geraetefrage darf den Scanschritt
                // nicht aufhalten.
                return false;
            }
        }
    }
}
