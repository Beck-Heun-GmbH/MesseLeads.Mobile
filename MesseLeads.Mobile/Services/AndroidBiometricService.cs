#if ANDROID
using Android.Content;
using Android.Content.PM;
using Android.Hardware.Biometrics;
using MesseLeads.Mobile.Localization;
using AndroidApp = Android.App.Application;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Fingerabdruck und Gesichtserkennung ueber den BiometricPrompt des Systems.
/// </summary>
/// <remarks>
/// Gebaut auf die Plattform-API statt auf AndroidX.Biometric, um keine
/// weitere Abhaengigkeit einzufuehren, deren Versionen sich mit denen des
/// MAUI-SDK beissen koennen. Preis dafuer: Android 10 (API 29) als Untergrenze,
/// denn erst dort gibt es BiometricManager.CanAuthenticate. Aeltere Geraete
/// melden schlicht "kein Sensor" und sehen die Einstellung gar nicht.
/// </remarks>
public sealed class AndroidBiometricService : IBiometricService
{
    // Rueckgabewerte von BiometricManager.CanAuthenticate. Als Zahl gelesen,
    // weil die Bindung die Konstanten je nach SDK-Stand unterschiedlich
    // benennt, die Werte selbst aber seit API 29 feststehen.
    private const int BiometricSuccess = 0;
    private const int ErrorHardwareUnavailable = 1;
    private const int ErrorNoneEnrolled = 11;
    private const int ErrorNoHardware = 12;

    public Task<BiometricAvailability> GetAvailabilityAsync()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            return Task.FromResult(BiometricAvailability.NoHardware);
        }

        if (AndroidApp.Context.GetSystemService(Context.BiometricService) is not BiometricManager manager)
        {
            return Task.FromResult(BiometricAvailability.NoHardware);
        }

        // CanAuthenticate() ohne Argument gilt ab API 30 als veraltet, tut
        // dort aber unveraendert seinen Dienst. Die Nachfolgerin verlangt eine
        // Angabe der zugelassenen Verfahren, deren Konstanten je nach Stand
        // der Bindung anders heissen - fuer die reine Ja-Nein-Frage, ob
        // ueberhaupt Biometrie bereitsteht, kein lohnender Tausch.
#pragma warning disable CA1422
        var availability = (int)manager.CanAuthenticate() switch
#pragma warning restore CA1422
        {
            BiometricSuccess => BiometricAvailability.Available,
            ErrorNoneEnrolled => BiometricAvailability.NotEnrolled,
            ErrorNoHardware => BiometricAvailability.NoHardware,
            ErrorHardwareUnavailable => BiometricAvailability.Unavailable,
            _ => BiometricAvailability.Unavailable
        };

        return Task.FromResult(availability);
    }

    public Task<BiometricMethod> GetMethodAsync()
    {
        var packageManager = AndroidApp.Context.PackageManager;

        if (packageManager is null || !OperatingSystem.IsAndroidVersionAtLeast(23))
        {
            return Task.FromResult(BiometricMethod.Unknown);
        }

        if (packageManager.HasSystemFeature(PackageManager.FeatureFingerprint))
        {
            return Task.FromResult(BiometricMethod.Fingerprint);
        }

        // "android.hardware.biometrics.face" gibt es als Konstante erst ab
        // API 29; der Name selbst ist stabil.
        if (packageManager.HasSystemFeature("android.hardware.biometrics.face"))
        {
            return Task.FromResult(BiometricMethod.Face);
        }

        return Task.FromResult(BiometricMethod.Unknown);
    }

    public async Task<bool> AuthenticateAsync(
        string reason,
        CancellationToken cancellationToken = default)
    {
        // Die Pruefung auf die Betriebssystemversion steht hier ein zweites
        // Mal, obwohl GetAvailabilityAsync sie schon macht: Der Analysator
        // sieht nicht durch einen Methodenaufruf hindurch und wuerde sonst
        // jeden Zugriff auf den BiometricPrompt anmahnen.
        if (!OperatingSystem.IsAndroidVersionAtLeast(29) ||
            await GetAvailabilityAsync() != BiometricAvailability.Available)
        {
            return false;
        }

        if (Platform.CurrentActivity is not { } activity ||
            activity.MainExecutor is not { } executor)
        {
            return false;
        }

        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var cancelSignal = new Android.OS.CancellationSignal();
        using var cancelRegistration = cancellationToken.Register(cancelSignal.Cancel);

        using var listener = new NegativeButtonListener();

        using var prompt = new BiometricPrompt.Builder(activity)
            .SetTitle(LocalizationService.Current.Get("Biometric_PromptTitle"))
            .SetSubtitle(reason)
            .SetNegativeButton(
                LocalizationService.Current.Get("Common_Cancel"),
                executor,
                listener)
            .Build();

        prompt.Authenticate(cancelSignal, executor, new AuthenticationCallback(completion));

        return await completion.Task;
    }

    /// <summary>
    /// Der Dialog verlangt einen Abbruch-Knopf mit Zuhoerer. Gedrueckt wird er
    /// vom System ohnehin als Fehler gemeldet, hier ist also nichts zu tun.
    /// </summary>
    private sealed class NegativeButtonListener : Java.Lang.Object, IDialogInterfaceOnClickListener
    {
        public void OnClick(IDialogInterface? dialog, int which)
        {
        }
    }

    private sealed class AuthenticationCallback : BiometricPrompt.AuthenticationCallback
    {
        private readonly TaskCompletionSource<bool> _completion;

        public AuthenticationCallback(TaskCompletionSource<bool> completion)
        {
            _completion = completion;
        }

        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult? result)
        {
            _completion.TrySetResult(true);
        }

        public override void OnAuthenticationError(
            BiometricErrorCode errorCode,
            Java.Lang.ICharSequence? errString)
        {
            // Abbruch, Sperre nach Fehlversuchen und fehlende Hardware kommen
            // alle hier an und bedeuten fuer uns dasselbe: kein Zugang.
            _completion.TrySetResult(false);
        }

        public override void OnAuthenticationFailed()
        {
            // Ein einzelner nicht erkannter Finger. Der Dialog laeuft weiter,
            // also hier bewusst nichts abschliessen.
        }
    }
}
#endif
