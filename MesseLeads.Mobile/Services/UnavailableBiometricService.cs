namespace MesseLeads.Mobile.Services;

/// <summary>
/// Platzhalter fuer Plattformen ohne eingebaute Biometrie-Anbindung.
/// </summary>
/// <remarks>
/// Betrifft das Windows-Ziel, das ausschliesslich der lokalen Entwicklung
/// dient. Windows Hello waere ueber UserConsentVerifier erreichbar, verlangt
/// in einer unverpackten App aber ein Fensterhandle ueber COM-Interop - fuer
/// ein reines Entwicklungsziel zu viel Aufwand.
/// </remarks>
public sealed class UnavailableBiometricService : IBiometricService
{
    public Task<BiometricAvailability> GetAvailabilityAsync()
    {
        return Task.FromResult(BiometricAvailability.NoHardware);
    }

    public Task<BiometricMethod> GetMethodAsync()
    {
        return Task.FromResult(BiometricMethod.Unknown);
    }

    public Task<bool> AuthenticateAsync(
        string reason,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(false);
    }
}
