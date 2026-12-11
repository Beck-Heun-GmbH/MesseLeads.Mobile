namespace MesseLeads.Mobile.Models;

public sealed class MobileLoginResponse
{
    public bool Success { get; set; }

    public string? Token { get; set; }

    public DateTime? ExpiresUtc { get; set; }

    public int? UserId { get; set; }

    public string? DisplayName { get; set; }

    public bool IsAdmin { get; set; }

    public bool MustChangePassword { get; set; }

    public string? Error { get; set; }

    /// <summary>
    /// Wann das Geraete-Token ablaeuft, das zu dieser Anmeldung gehoert.
    /// Nur von <c>api/mobile/auth/refresh</c> gefuellt.
    /// </summary>
    public DateTime? DeviceTokenExpiresUtc { get; set; }

    /// <summary>
    /// Der Server war nicht erreichbar - im Gegensatz zu "Server hat
    /// abgelehnt".
    /// </summary>
    /// <remarks>
    /// Rein clientseitig und vom Server nie gesetzt. Die Unterscheidung
    /// entscheidet, ob die Loginseite auf die Offline-Anmeldung ausweichen
    /// darf: Ein falsches Passwort darf das nicht ausloesen, ein Funkloch
    /// schon.
    /// </remarks>
    public bool NetworkUnavailable { get; set; }
}
