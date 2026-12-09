namespace MesseLeads.Mobile.Models;

/// <summary>
/// Antwort auf das Ausstellen eines Geraete-Tokens.
/// </summary>
/// <remarks>
/// Das Token kommt genau einmal im Klartext zurueck; der Server haelt nur
/// seinen Abdruck. Geht es hier verloren, hilft nur neu ausstellen.
/// </remarks>
public sealed class MobileDeviceTokenResponse
{
    public bool Success { get; set; }

    public string? DeviceToken { get; set; }

    public DateTime? ExpiresUtc { get; set; }

    public string? Error { get; set; }
}
