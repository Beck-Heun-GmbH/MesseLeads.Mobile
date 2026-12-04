using SQLite;

namespace MesseLeads.Mobile.Models;

public sealed class LocalSyncHistory
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

    public DateTime FinishedUtc { get; set; } = DateTime.UtcNow;

    public bool Success { get; set; }

    public string Trigger { get; set; } = "Manuell";

    /// <summary>
    /// Besitzer des Eintrags, siehe <c>AuthSessionService.GetOwnerKeyAsync</c>.
    /// </summary>
    [Indexed]
    public string? OwnerKey { get; set; }

    public int LeadTotal { get; set; }

    public int LeadSynced { get; set; }

    public int LeadFailed { get; set; }

    public int ImageSynced { get; set; }

    public int ImageFailed { get; set; }

    public string Message { get; set; } = "";

    /// <summary>
    /// Lokale Kennungen der Leads, die dieser Lauf angefasst hat -
    /// uebertragene wie gescheiterte, getrennt durch Semikolon.
    /// </summary>
    /// <remarks>
    /// Damit fuehrt ein Tippen auf den Eintrag zum Lead. Eintraege aus der
    /// Zeit vor diesem Feld bleiben leer und damit nicht anwaehlbar; sie
    /// nachtraeglich zu raten, ginge nicht - derselbe Lead kann in mehreren
    /// Laeufen vorkommen.
    /// </remarks>
    public string? LeadLocalIds { get; set; }
}
