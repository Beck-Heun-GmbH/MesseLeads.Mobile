namespace MesseLeads.Mobile.Models;

/// <summary>
/// Zaehler der Startseite: heute erfasst, an der gewaehlten Messe erfasst,
/// offene Entwuerfe.
/// </summary>
public sealed record HomeLeadStats(int Today, int TradeFair, int Drafts)
{
    public static HomeLeadStats Empty { get; } = new(0, 0, 0);
}

/// <summary>
/// Was beim letzten Versuch nicht auf den Server kam.
/// </summary>
public sealed record FailedUploads(PendingUploadCounts Counts, string? LastError)
{
    public static FailedUploads None { get; } = new(PendingUploadCounts.Empty, null);

    public bool HasAny => Counts.HasAny;
}
