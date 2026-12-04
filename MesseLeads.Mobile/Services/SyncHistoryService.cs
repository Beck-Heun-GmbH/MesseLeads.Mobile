using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Protokoll der Synchronisationslaeufe.
/// </summary>
/// <remarks>
/// Wie die Leads selbst ist der Verlauf auf den angemeldeten Benutzer
/// begrenzt. Er enthaelt zwar keine Besucherdaten, verraet einem Kollegen auf
/// einem geteilten Geraet aber, wer wann wie viel erfasst hat.
/// </remarks>
public sealed class SyncHistoryService
{
    /// <summary>
    /// Wie viele Laeufe je Benutzer aufgehoben werden.
    /// </summary>
    /// <remarks>
    /// Angezeigt werden ohnehin nur die letzten 25. Geloescht wurde bisher
    /// nie - mit der automatischen Synchronisation kommen jetzt deutlich mehr
    /// Eintraege zusammen als frueher, und eine Tabelle, die nur waechst,
    /// macht nach zwei Messejahren niemanden gluecklich.
    /// </remarks>
    private const int KeepPerOwner = 200;

    private readonly LocalDatabaseService _databaseService;
    private readonly AuthSessionService _authSessionService;

    public SyncHistoryService(
        LocalDatabaseService databaseService,
        AuthSessionService authSessionService)
    {
        _databaseService = databaseService;
        _authSessionService = authSessionService;
    }

    public async Task AddAsync(
        DateTime startedUtc,
        DateTime finishedUtc,
        LeadSyncResult result,
        string trigger)
    {
        var db = await _databaseService.GetDatabaseAsync();
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        await db.InsertAsync(new LocalSyncHistory
        {
            StartedUtc = startedUtc,
            FinishedUtc = finishedUtc,
            Success = result.Success,
            Trigger = trigger,
            OwnerKey = ownerKey,
            LeadTotal = result.Total,
            LeadSynced = result.Synced,
            LeadFailed = result.Failed,
            ImageSynced = result.ImageSynced,
            ImageFailed = result.ImageFailed,
            Message = result.Message,
            LeadLocalIds = SyncRunLog.FormatLeadIds(result.LeadLocalIds)
        });

        await PruneAsync(ownerKey);
    }

    /// <summary>
    /// Haelt den Verlauf je Benutzer auf <see cref="KeepPerOwner"/> Eintraege.
    /// </summary>
    /// <remarks>
    /// Nur die eigenen: Auf einem geteilten Geraet raeumt niemand dem
    /// Kollegen den Verlauf weg - dieselbe Linie, der auch das Loeschen und
    /// das Lesen der Leads folgen.
    /// </remarks>
    private async Task PruneAsync(string? ownerKey)
    {
        if (ownerKey is null)
        {
            return;
        }

        var db = await _databaseService.GetDatabaseAsync();

        await db.ExecuteAsync(
            """
            DELETE FROM LocalSyncHistory
            WHERE OwnerKey = ?
              AND Id NOT IN (
                  SELECT Id FROM LocalSyncHistory
                  WHERE OwnerKey = ?
                  ORDER BY StartedUtc DESC
                  LIMIT ?)
            """,
            ownerKey,
            ownerKey,
            KeepPerOwner);
    }

    /// <summary>
    /// Ordnet Eintraege ohne Besitzer dem angemeldeten Benutzer zu. Gegenstueck
    /// zu <c>LocalLeadService.ClaimUnassignedLeadsAsync</c> fuer den Altbestand.
    /// </summary>
    public async Task<int> ClaimUnassignedEntriesAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return 0;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.ExecuteAsync(
            "UPDATE LocalSyncHistory SET OwnerKey = ? WHERE OwnerKey IS NULL",
            ownerKey);
    }

    public async Task<List<LocalSyncHistory>> GetRecentAsync(int take = 25)
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return [];
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalSyncHistory>()
            .Where(x => x.OwnerKey == ownerKey)
            .OrderByDescending(x => x.StartedUtc)
            .Take(take)
            .ToListAsync();
    }
}
