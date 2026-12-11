using System.Globalization;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Ein Benutzer, der sich auf einem geteilten Geraet schon angemeldet hat.
/// </summary>
/// <remarks>
/// Zweierlei haengt daran:
/// <list type="bullet">
/// <item>die PIN fuer die schnelle Anmeldung, 7 Tage ab der letzten Anmeldung
/// mit Passwort;</item>
/// <item>das Geraete-Token des Benutzers. Mit ihm laedt die App seine Leads
/// im Hintergrund hoch, auch wenn gerade ein Kollege angemeldet ist - in
/// seinem Namen, wie es der Server verlangt.</item>
/// </list>
/// Entfernt ein Admin den Benutzer, verschwindet nur die PIN. Das Token
/// bleibt, bis seine offenen Leads hochgeladen sind.
/// </remarks>
public sealed class DeviceAccount
{
    public int UserId { get; set; }

    public string UserName { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public bool IsAdmin { get; set; }

    public DateTime LastPasswordLoginUtc { get; set; }

    public string? PinSalt { get; set; }

    public string? PinHash { get; set; }

    public int FailedPinAttempts { get; set; }

    public string? DeviceToken { get; set; }

    public DateTime? DeviceTokenExpiresUtc { get; set; }

    /// <summary>
    /// Ein Admin hat den Benutzer entfernt oder den Modus ausgeschaltet. Das
    /// Konto bleibt nur noch, bis seine offenen Leads hochgeladen sind.
    /// </summary>
    public bool IsRemoved { get; set; }

    /// <summary>Derselbe Schluessel wie <c>AuthSessionService.GetOwnerKeyAsync</c>.</summary>
    public string OwnerKey => OwnerKeyFor(UserId);

    public bool HasPin => !string.IsNullOrEmpty(PinHash);

    public bool IsPinLocked => FailedPinAttempts >= DevicePin.MaximumAttempts;

    public DateTime PinValidUntilUtc => LastPasswordLoginUtc.Add(DevicePin.Validity);

    /// <summary>Erscheint in der Auswahl auf der Loginseite.</summary>
    public bool CanSignInWithPinAt(DateTime utcNow) =>
        !IsRemoved && HasPin && !IsPinLocked && utcNow < PinValidUntilUtc;

    public static string OwnerKeyFor(int userId) =>
        "id:" + userId.ToString(CultureInfo.InvariantCulture);
}
