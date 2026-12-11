using SQLite;

namespace MesseLeads.Mobile.Models;

public sealed class LocalLeadImage
{
    [PrimaryKey]
    public Guid LocalImageId { get; set; } = Guid.NewGuid();

    [Indexed]
    public Guid LeadLocalId { get; set; }

    public int? ServerImageId { get; set; }

    public string LocalFilePath { get; set; } = "";

    public string ImageType { get; set; } = "BusinessCard";

    public string? OcrRawText { get; set; }

    public string? OcrParsedJson { get; set; }

    public string SyncStatus { get; set; } = "Pending";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Wie oft der Upload dieses Fotos bereits scheiterte.</summary>
    public int SyncRetryCount { get; set; }

    /// <summary>
    /// Fruehester Zeitpunkt fuer den naechsten automatischen Versuch.
    /// </summary>
    /// <remarks>
    /// Ein Foto, das der Server dauerhaft ablehnt, loeste vorher alle zwei
    /// Minuten einen automatischen Lauf aus, und jeder davon landete als Fehler
    /// im Verlauf. Es gilt dieselbe Staffel wie fuer Leads
    /// (<see cref="SyncBackoff"/>).
    /// </remarks>
    public DateTime? NextRetryUtc { get; set; }

    public string? LastSyncError { get; set; }
}