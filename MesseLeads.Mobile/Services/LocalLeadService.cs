using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Zugriff auf die lokal gespeicherten Leads.
/// </summary>
/// <remarks>
/// Saemtliche lesenden Abfragen sind auf den angemeldeten Benutzer begrenzt
/// (<c>AuthSessionService.GetOwnerKeyAsync</c>). Auf einem Standgeraet, das
/// mehrere Mitarbeiter nacheinander nutzen, sieht damit niemand die Leads
/// eines Kollegen - und vor allem laedt niemand sie unter seinem eigenen Token
/// hoch, was sie dem falschen Besitzer zuordnen wuerde.
///
/// Wichtig: Das ist eine Abgrenzung, keine Loeschung. Die Daten liegen
/// weiterhin in derselben Datenbank. Wer Lesezugriff auf das Dateisystem des
/// Geraets hat, kommt an alles heran.
/// </remarks>
public sealed class LocalLeadService
{
    private readonly LocalDatabaseService _databaseService;
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly AuthSessionService _authSessionService;

    public LocalLeadService(
        LocalDatabaseService databaseService,
        TradeFairSelectionService tradeFairSelectionService,
        AuthSessionService authSessionService)
    {
        _databaseService = databaseService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _authSessionService = authSessionService;
    }

    public async Task<LocalLead> CreateDraftAsync()
    {
        var displayName = await SecureStorage.GetAsync("display_name");
        var tradeFair = await _tradeFairSelectionService.GetSelectedAsync();

        var lead = new LocalLead
        {
            LocalId = Guid.NewGuid(),
            SyncStatus = "Draft",
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            OwnerUser = displayName,
            OwnerKey = await _authSessionService.GetOwnerKeyAsync(),
            TradeFairKey = tradeFair?.Key,
            TradeFair = tradeFair?.Label,
            // Der Messetag haengt am Kalendertag der Erfassung, nicht an UTC:
            // ein Lead vom spaeten Abend gehoert zum laufenden Messetag.
            VisitDayNumber = tradeFair?.VisitDayNumber(DateOnly.FromDateTime(DateTime.Now))
        };

        var db = await _databaseService.GetDatabaseAsync();
        await db.InsertAsync(lead);

        return lead;
    }

    public async Task<List<LocalLead>> GetAllAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return [];
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey)
            .OrderByDescending(x => x.UpdatedUtc)
            .ToListAsync();
    }

    public async Task<List<LocalLead>> GetDraftsAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return [];
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey &&
                        (x.SyncStatus == "Draft" || x.SyncStatus == "PendingUpload"))
            .OrderByDescending(x => x.UpdatedUtc)
            .ToListAsync();
    }

    public async Task<List<LocalLead>> GetHistoryAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return [];
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey &&
                        (x.SyncStatus == "Synced" || x.SyncStatus == "PendingUpdate"))
            .OrderByDescending(x => x.UpdatedUtc)
            .ToListAsync();
    }

    public async Task<LocalLead?> GetAsync(Guid localId)
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return null;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLead>()
            .FirstOrDefaultAsync(x => x.LocalId == localId && x.OwnerKey == ownerKey);
    }

    public async Task SaveAsync(LocalLead lead)
    {
        lead.UpdatedUtc = DateTime.UtcNow;

        if (lead.SyncStatus == "Synced")
        {
            lead.SyncStatus = "PendingUpdate";
        }

        // Wer den Lead anfasst, hat moeglicherweise genau das korrigiert,
        // woran der Upload scheiterte. Ihn dann noch eine Stunde zurueckhalten
        // waere die falsche Antwort.
        lead.NextRetryUtc = null;

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(lead);
    }

    public async Task DeleteAsync(LocalLead lead)
    {
        var db = await _databaseService.GetDatabaseAsync();

        var images = await db.Table<LocalLeadImage>()
            .Where(x => x.LeadLocalId == lead.LocalId)
            .ToListAsync();

        foreach (var image in images)
        {
            DeleteImageFile(image.LocalFilePath);
            await db.DeleteAsync(image);
        }

        await db.DeleteAsync(lead);
    }

    /// <param name="respectBackoff">
    /// Bei <c>true</c> bleiben Leads aussen vor, deren Wartezeit nach einem
    /// Fehlschlag noch laeuft. Automatische Laeufe setzen das, vom Benutzer
    /// angestossene nicht - wer selbst tippt, meint jetzt.
    /// </param>
    public async Task<List<LocalLead>> GetPendingSyncAsync(bool respectBackoff = false)
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return [];
        }

        var db = await _databaseService.GetDatabaseAsync();

        var pending = await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey &&
                        (x.SyncStatus == "PendingUpload" || x.SyncStatus == "PendingUpdate"))
            .OrderBy(x => x.UpdatedUtc)
            .ToListAsync();

        if (!respectBackoff)
        {
            return pending;
        }

        // Im Speicher gefiltert: Die Liste ist klein, und ein Vergleich auf
        // einer nullbaren Datumsspalte ist in der LINQ-Uebersetzung von
        // sqlite-net heikler als er wert waere.
        var nowUtc = DateTime.UtcNow;

        return pending
            .Where(x => SyncBackoff.IsDue(x.NextRetryUtc, nowUtc))
            .ToList();
    }

    public async Task MarkSyncedAsync(LocalLead lead, int serverId)
    {
        lead.ServerId = serverId;
        lead.SyncStatus = "Synced";
        lead.LastSyncError = null;
        lead.LastSyncedUtc = DateTime.UtcNow;
        lead.UpdatedUtc = DateTime.UtcNow;
        lead.NextRetryUtc = null;
        lead.SyncRetryCount = 0;

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(lead);
    }

    public async Task MarkSyncFailedAsync(LocalLead lead, string error)
    {
        lead.SyncRetryCount++;
        lead.LastSyncError = error;
        lead.UpdatedUtc = DateTime.UtcNow;
        lead.NextRetryUtc = SyncBackoff.GetNextRetryUtc(lead.SyncRetryCount, DateTime.UtcNow);

        var db = await _databaseService.GetDatabaseAsync();
        await db.UpdateAsync(lead);
    }

    public async Task<int> CountDraftsAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return 0;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey &&
                        (x.SyncStatus == "Draft" || x.SyncStatus == "PendingUpload"))
            .CountAsync();
    }

    public async Task<int> CountHistoryAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return 0;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey &&
                        (x.SyncStatus == "Synced" || x.SyncStatus == "PendingUpdate"))
            .CountAsync();
    }

    /// <summary>
    /// Offene Uploads, nach Leads und Fotos getrennt.
    /// </summary>
    /// <remarks>
    /// Frueher eine einzige Summe. Drei Leads mit je einem Foto ergaben
    /// "6 Upload(s) warten" - eine Zahl, die zu nichts passte, was der
    /// Benutzer erfasst hatte.
    /// </remarks>
    public async Task<PendingUploadCounts> CountPendingAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return PendingUploadCounts.Empty;
        }

        var db = await _databaseService.GetDatabaseAsync();

        var pendingLeads = await db.Table<LocalLead>()
            .Where(x => x.OwnerKey == ownerKey &&
                        (x.SyncStatus == "PendingUpload" || x.SyncStatus == "PendingUpdate"))
            .CountAsync();

        // Bilder haengen am Lead, nicht am Benutzer - deshalb ueber den Join.
        //
        // Und zwar nur die Bilder, die ein Lauf auch wirklich abholt: Ein Foto
        // geht entweder mit seinem Lead raus (Status PendingUpload oder
        // PendingUpdate) oder in der Nachlese, die nur Leads mit Server-Kennung
        // kennt. Ein Foto an einem unfertigen Entwurf faellt in keinen der
        // beiden Faelle - der Server kennt den Lead noch nicht und wuerde den
        // Upload mit "Lead wurde auf dem Server nicht gefunden" ablehnen.
        // Gezaehlt wurde es trotzdem, weshalb "2 Fotos warten" nach jedem Lauf
        // stehen blieb. Es wartet nicht, es gehoert zum Entwurf und geht mit
        // ihm raus, sobald er abgeschlossen ist; bis dahin steht er in der
        // Entwurfsliste. Dieselbe Grenze zieht der Zaehler auch bei den Leads
        // selbst, die Entwuerfe ebenfalls nicht mitzaehlen.
        var pendingImages = await db.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM LocalLeadImage AS i
            INNER JOIN LocalLead AS l ON l.LocalId = i.LeadLocalId
            WHERE i.SyncStatus = 'Pending'
              AND l.OwnerKey = ?
              AND (l.SyncStatus = 'PendingUpload'
                   OR l.SyncStatus = 'PendingUpdate'
                   OR l.ServerId IS NOT NULL)
            """,
            ownerKey);

        return new PendingUploadCounts(pendingLeads, pendingImages);
    }

    /// <summary>
    /// Zahl der offenen Leads, die einem anderen Benutzer gehoeren.
    /// </summary>
    /// <remarks>
    /// Die kann niemand ausser ihrem Besitzer hochladen, weil dafuer dessen
    /// Token noetig ist. Ohne Hinweis lagen sie unsichtbar auf dem Geraet und
    /// gingen beim naechsten Zuruecksetzen verloren.
    /// </remarks>
    public async Task<int> CountForeignPendingAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return 0;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM LocalLead
            WHERE (SyncStatus = 'PendingUpload' OR SyncStatus = 'PendingUpdate')
              AND (OwnerKey IS NULL OR OwnerKey <> ?)
            """,
            ownerKey);
    }

    /// <summary>
    /// Ordnet Leads ohne Besitzer dem angemeldeten Benutzer zu.
    /// </summary>
    /// <remarks>
    /// Einmalige Nachwirkung der Einfuehrung von <c>OwnerKey</c>: Alles, was
    /// vor dem Update angelegt wurde, hat keinen Besitzer. Wuerde es
    /// unzugeordnet bleiben, waere es fuer jeden unsichtbar und der Benutzer
    /// stuende vor einer leeren Entwurfsliste. Es dem ersten Benutzer
    /// zuzuschlagen, der sich nach dem Update anmeldet, trifft den Regelfall:
    /// Auf dem Geraet war bisher genau einer unterwegs.
    /// </remarks>
    public async Task<int> ClaimUnassignedLeadsAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return 0;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.ExecuteAsync(
            "UPDATE LocalLead SET OwnerKey = ? WHERE OwnerKey IS NULL",
            ownerKey);
    }

    /// <summary>
    /// Loescht Leads, Fotos und Sync-Verlauf des angemeldeten Benutzers.
    /// </summary>
    /// <remarks>
    /// Bewusst nur die eigenen Daten: Auf einem geteilten Geraet sollen die
    /// Leads eines Kollegen eine Aufraeumaktion ueberstehen - er kann sie
    /// sonst nicht mehr hochladen, weil dafuer sein Token noetig ist.
    ///
    /// Das blosse Abmelden loescht weiterhin nichts, damit beim Zurueckwechseln
    /// alles wieder da ist.
    /// </remarks>
    /// <returns>Zahl der geloeschten Leads.</returns>
    public async Task<int> DeleteOwnDataAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return 0;
        }

        var db = await _databaseService.GetDatabaseAsync();

        // Die Dateien zuerst, solange die Datenbank noch sagt, welche dazu
        // gehoeren - danach waeren sie nicht mehr zuzuordnen.
        var ownLeadIds = (await db.Table<LocalLead>()
                .Where(x => x.OwnerKey == ownerKey)
                .ToListAsync())
            .Select(x => x.LocalId)
            .ToHashSet();

        if (ownLeadIds.Count > 0)
        {
            var images = await db.Table<LocalLeadImage>().ToListAsync();

            foreach (var image in images.Where(x => ownLeadIds.Contains(x.LeadLocalId)))
            {
                DeleteImageFile(image.LocalFilePath);
            }
        }

        await db.ExecuteAsync(
            """
            DELETE FROM LocalLeadImage
            WHERE LeadLocalId IN (SELECT LocalId FROM LocalLead WHERE OwnerKey = ?)
            """,
            ownerKey);

        var deletedLeads = await db.ExecuteAsync(
            "DELETE FROM LocalLead WHERE OwnerKey = ?",
            ownerKey);

        await db.ExecuteAsync(
            "DELETE FROM LocalSyncHistory WHERE OwnerKey = ?",
            ownerKey);

        return deletedLeads;
    }

    private static void DeleteImageFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception)
        {
            // Eine gesperrte oder bereits entfernte Datei darf das Loeschen des
            // Datensatzes nicht aufhalten - sonst bleibt eine Karteileiche zurueck.
        }
    }
}
