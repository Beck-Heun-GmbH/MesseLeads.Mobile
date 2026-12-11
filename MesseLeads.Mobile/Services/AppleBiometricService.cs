#if IOS || MACCATALYST
using LocalAuthentication;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Face ID und Touch ID ueber das LocalAuthentication-Framework.
/// </summary>
/// <remarks>
/// Ohne NSFaceIDUsageDescription in der Info.plist beendet iOS die App beim
/// ersten Face-ID-Versuch wortlos. Der Eintrag ist deshalb Pflicht, auch wenn
/// Touch-ID-Geraete ihn nicht brauchen.
/// </remarks>
public sealed class AppleBiometricService : IBiometricService
{
    private const LAPolicy Policy = LAPolicy.DeviceOwnerAuthenticationWithBiometrics;

    public Task<BiometricAvailability> GetAvailabilityAsync()
    {
        using var context = new LAContext();

        if (context.CanEvaluatePolicy(Policy, out var error))
        {
            return Task.FromResult(BiometricAvailability.Available);
        }

        var availability = (LAStatus)(long)(error?.Code ?? 0) switch
        {
            LAStatus.BiometryNotAvailable => BiometricAvailability.NoHardware,
            LAStatus.BiometryNotEnrolled => BiometricAvailability.NotEnrolled,
            _ => BiometricAvailability.Unavailable
        };

        return Task.FromResult(availability);
    }

    public Task<BiometricMethod> GetMethodAsync()
    {
        using var context = new LAContext();

        // BiometryType steht erst fest, nachdem die Richtlinie einmal geprueft
        // wurde; vorher meldet iOS None, auch auf einem Face-ID-Geraet.
        context.CanEvaluatePolicy(Policy, out _);

        var method = context.BiometryType switch
        {
            LABiometryType.FaceId => BiometricMethod.Face,
            LABiometryType.TouchId => BiometricMethod.Fingerprint,
            _ => BiometricMethod.Unknown
        };

        return Task.FromResult(method);
    }

    public async Task<bool> AuthenticateAsync(
        string reason,
        CancellationToken cancellationToken = default)
    {
        using var context = new LAContext
        {
            LocalizedCancelTitle = LocalizationService.Current.Get("Common_Cancel")
        };

        if (!context.CanEvaluatePolicy(Policy, out _))
        {
            return false;
        }

        try
        {
            var result = await context.EvaluatePolicyAsync(Policy, reason);
            return result.Item1;
        }
        catch (Exception)
        {
            // Abbruch durch den Benutzer und Sperre nach Fehlversuchen landen
            // beide hier. Beides ist schlicht ein Nein.
            return false;
        }
    }
}
#endif
