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

        await db.InsertAsync(new LocalSyncHistory
        {
            StartedUtc = startedUtc,
            FinishedUtc = finishedUtc,
            Success = result.Success,
            Trigger = trigger,
            OwnerKey = await _authSessionService.GetOwnerKeyAsync(),
            LeadTotal = result.Total,
            LeadSynced = result.Synced,
            LeadFailed = result.Failed,
            ImageSynced = result.ImageSynced,
            ImageFailed = result.ImageFailed,
            Message = result.Message
        });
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
