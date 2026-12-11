namespace MesseLeads.Mobile.Services;

/// <summary>
/// Ausgang eines Lesezugriffs auf den biometrisch geschuetzten Speicher.
/// </summary>
public enum VaultReadStatus
{
    Success,

    /// <summary>Der Benutzer hat die Abfrage abgebrochen.</summary>
    Cancelled,

    /// <summary>
    /// Der Eintrag ist weg oder nicht mehr lesbar - etwa weil im Geraet ein
    /// weiteres Gesicht oder ein weiterer Finger hinterlegt wurde. Dann ist
    /// das Token verloren und die Anmeldung mit Passwort noetig.
    /// </summary>
    Invalidated,

    /// <summary>Gescheitert, ohne dass der Eintrag verloren waere.</summary>
    Failed
}

public sealed record VaultReadResult(VaultReadStatus Status, string? Secret = null);

/// <summary>
/// Speicher fuer ein Geheimnis, das sich nur nach erfolgreicher Biometrie
/// lesen laesst.
/// </summary>
/// <remarks>
/// Vorher lag das Geraete-Token im normalen Schluesselbund, und die
/// Face-ID-Abfrage war nur ein Ja oder Nein davor. Wer an den Schluesselbund
/// kam - etwa auf einem manipulierten Geraet -, brauchte kein Gesicht. Jetzt
/// gibt das Betriebssystem das Token erst nach der Biometrie heraus; die
/// Abfrage selbst ist das Schloss.
/// </remarks>
public interface IBiometricVault
{
    /// <summary>Ob es den geschuetzten Speicher auf dieser Plattform gibt.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// Legt das Geheimnis ab und ersetzt ein frueheres. Fragt nicht nach
    /// Biometrie.
    /// </summary>
    /// <returns>Falsch, wenn das Geraet es nicht zulaesst, etwa ohne Geraetecode.</returns>
    Task<bool> SaveAsync(string secret);

    /// <summary>Zeigt die Biometrie-Abfrage und liefert danach das Geheimnis.</summary>
    Task<VaultReadResult> ReadAsync(string reason, CancellationToken cancellationToken = default);

    void Delete();
}

/// <summary>Fuer Plattformen ohne geschuetzten Speicher; das Token bleibt dann im Schluesselbund.</summary>
public sealed class UnavailableBiometricVault : IBiometricVault
{
    public bool IsSupported => false;

    public Task<bool> SaveAsync(string secret) => Task.FromResult(false);

    public Task<VaultReadResult> ReadAsync(string reason, CancellationToken cancellationToken = default) =>
        Task.FromResult(new VaultReadResult(VaultReadStatus.Failed));

    public void Delete()
    {
    }
}
