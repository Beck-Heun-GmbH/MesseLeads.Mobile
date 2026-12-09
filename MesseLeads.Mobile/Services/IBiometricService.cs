namespace MesseLeads.Mobile.Services;

/// <summary>
/// Zustand der Biometrie auf diesem Geraet.
/// </summary>
/// <remarks>
/// Die Faelle sind getrennt, weil die Oberflaeche sie unterschiedlich
/// behandelt: Ohne Sensor bleibt die Einstellung ganz verborgen, bei
/// fehlender Einrichtung ist der Hinweis "im Geraet einrichten" das einzig
/// Hilfreiche.
/// </remarks>
public enum BiometricAvailability
{
    /// <summary>Sensor vorhanden und eingerichtet.</summary>
    Available,

    /// <summary>Kein Sensor oder zu altes Betriebssystem.</summary>
    NoHardware,

    /// <summary>Sensor vorhanden, aber kein Finger beziehungsweise Gesicht hinterlegt.</summary>
    NotEnrolled,

    /// <summary>Vorhanden, aber gerade gesperrt - etwa nach zu vielen Fehlversuchen.</summary>
    Unavailable
}

/// <summary>
/// Welches Verfahren das Geraet anbietet. Dient nur der Beschriftung.
/// </summary>
public enum BiometricMethod
{
    /// <summary>Unbekannt - die Oberflaeche spricht dann allgemein von Biometrie.</summary>
    Unknown,
    Fingerprint,
    Face
}

/// <summary>
/// Prueft den Geraetebesitzer per Fingerabdruck oder Gesichtserkennung.
/// </summary>
/// <remarks>
/// Der Dienst gibt nur ein Ja oder Nein zurueck. Die biometrischen Merkmale
/// selbst verlassen das Betriebssystem nie und sind fuer die App unsichtbar.
/// </remarks>
public interface IBiometricService
{
    Task<BiometricAvailability> GetAvailabilityAsync();

    Task<BiometricMethod> GetMethodAsync();

    /// <summary>
    /// Zeigt die Abfrage des Betriebssystems und wartet auf das Ergebnis.
    /// </summary>
    /// <returns>Wahr nur bei erfolgreicher Pruefung; Abbruch zaehlt als Nein.</returns>
    Task<bool> AuthenticateAsync(string reason, CancellationToken cancellationToken = default);
}
