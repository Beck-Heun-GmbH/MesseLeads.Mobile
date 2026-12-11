using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Localization;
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
        var ownerKey = await _authSessionService.GetOwnerKeyAsync()
            ?? throw new InvalidOperationException(LocalizationService.Current.Get("Common_SessionExpired"));
        var displayName = await _authSessionService.GetDisplayNameAsync();
        var tradeFair = await _tradeFairSelectionService.GetSelectedAsync();

        var lead = new LocalLead
        {
            LocalId = Guid.NewGuid(),
            SyncStatus = "Draft",
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            OwnerUser = displayName,
            OwnerKey = ownerKey,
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

        return ownerKey is null ? [] : await GetAllForOwnerAsync(ownerKey);
    }

    /// <summary>
    /// Alle Leads eines bestimmten Besitzers - fuer den Hintergrund-Upload
    /// auf geteilten Geraeten, nie fuer die Anzeige.
    /// </summary>
    public async Task<List<LocalLead>> GetAllForOwnerAsync(string ownerKey)
    {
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
        var db = await _databaseService.GetDatabaseAsync();

        // Der Synchronisationslauf schreibt seinen Stand direkt in die
        // Datenbank (siehe MarkSyncedAsync). Das Objekt, das der Wizard in der
        // Hand haelt, kennt ihn nicht: Ohne diesen Abgleich setzte das naechste
        // Speichern einen gerade hochgeladenen Lead auf "PendingUpload" ohne
        // Server-Kennung zurueck, und er ginge ein zweites Mal raus.
        var stored = await db.Table<LocalLead>()
            .FirstOrDefaultAsync(x => x.LocalId == lead.LocalId);

        if (stored is not null)
        {
            lead.ServerId ??= stored.ServerId;
            lead.LastSyncedUtc = stored.LastSyncedUtc ?? lead.LastSyncedUtc;

            if (stored.SyncStatus is "Synced" or "PendingUpdate" &&
                lead.SyncStatus is "PendingUpload" or "Synced")
            {
                lead.SyncStatus = stored.SyncStatus;
            }
        }

        lead.UpdatedUtc = DateTime.UtcNow;

        if (lead.SyncStatus == "Synced")
        {
            lead.SyncStatus = "PendingUpdate";
        }

        // Wer den Lead anfasst, hat moeglicherweise genau das korrigiert,
        // woran der Upload scheiterte. Ihn dann noch eine Stunde zurueckhalten
        // waere die falsche Antwort.
        lead.NextRetryUtc = null;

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

        return ownerKey is null ? [] : await GetPendingSyncForOwnerAsync(ownerKey, respectBackoff);
    }

    /// <inheritdoc cref="GetPendingSyncAsync"/>
    public async Task<List<LocalLead>> GetPendingSyncForOwnerAsync(string ownerKey, bool respectBackoff = false)
    {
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

    /// <summary>
    /// Vermerkt einen erfolgreichen Upload.
    /// </summary>
    /// <remarks>
    /// Schreibt nur die Spalten, die der Synchronisation gehoeren - nicht die
    /// ganze Zeile. Der Lauf haelt den Lead seit seinem Start im Speicher;
    /// speicherte der Benutzer in der Zwischenzeit eine Aenderung, haette das
    /// Zurueckschreiben der alten Zeile sie still ueberschrieben und den Lead
    /// trotzdem als "Synced" gefuehrt.
    ///
    /// Hat sich der Lead seit dem Lesen geaendert (<c>UpdatedUtc</c> weicht ab),
    /// ging ein veralteter Stand raus. Er bleibt dann als "PendingUpdate" offen,
    /// und der naechste Lauf liefert die Aenderung nach.
    /// </remarks>
    public async Task MarkSyncedAsync(LocalLead lead, int serverId)
    {
        var nowUtc = DateTime.UtcNow;
        var db = await _databaseService.GetDatabaseAsync();

        await db.ExecuteAsync(
            LeadSyncSql.MarkSynced,
            serverId,
            lead.UpdatedUtc,
            nowUtc,
            lead.TradeFairKey,
            lead.TradeFair,
            lead.LocalId);

        var stored = await db.Table<LocalLead>()
            .FirstOrDefaultAsync(x => x.LocalId == lead.LocalId);

        lead.ServerId = serverId;
        lead.LastSyncError = null;
        lead.LastSyncedUtc = nowUtc;
        lead.NextRetryUtc = null;
        lead.SyncRetryCount = 0;
        lead.SyncStatus = stored?.SyncStatus ?? "Synced";
    }

    /// <summary>
    /// Vermerkt einen gescheiterten Upload.
    /// </summary>
    /// <remarks>
    /// Wie <see cref="MarkSyncedAsync"/> nur die Sync-Spalten, damit eine
    /// zwischenzeitliche Aenderung des Benutzers erhalten bleibt. Hat er den
    /// Lead in der Zwischenzeit angefasst, beginnt die Wartezeit nicht neu -
    /// er hat womoeglich genau den Fehler behoben.
    /// </remarks>
    public async Task MarkSyncFailedAsync(LocalLead lead, string error)
    {
        var retryCount = lead.SyncRetryCount + 1;
        var nextRetryUtc = SyncBackoff.GetNextRetryUtc(retryCount, DateTime.UtcNow);
        var db = await _databaseService.GetDatabaseAsync();

        await db.ExecuteAsync(
            LeadSyncSql.MarkSyncFailed,
            retryCount,
            error,
            lead.UpdatedUtc,
            nextRetryUtc,
            lead.LocalId);

        lead.SyncRetryCount = retryCount;
        lead.LastSyncError = error;
        lead.NextRetryUtc = nextRetryUtc;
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
    /// Zahl der offenen Fotos des Benutzers, die ein automatischer Lauf jetzt
    /// abholen wuerde.
    /// </summary>
    /// <remarks>
    /// Dieselbe Abgrenzung wie in <see cref="CountPendingAsync"/>, zusaetzlich
    /// ohne Fotos, deren Wartezeit nach einem Fehlschlag noch laeuft.
    /// </remarks>
    /// <summary>
    /// Besitzer, von denen noch etwas hochzuladen ist: offene Leads oder
    /// offene Fotos zu schon uebertragenen Leads.
    /// </summary>
    public async Task<IReadOnlySet<string>> GetOwnersWithPendingWorkAsync()
    {
        var db = await _databaseService.GetDatabaseAsync();

        var owners = await db.QueryScalarsAsync<string>(
            """
            SELECT DISTINCT l.OwnerKey
            FROM LocalLead AS l
            WHERE l.OwnerKey IS NOT NULL
              AND (l.SyncStatus = 'PendingUpload'
                   OR l.SyncStatus = 'PendingUpdate'
                   OR (l.ServerId IS NOT NULL AND EXISTS (
                        SELECT 1 FROM LocalLeadImage AS i
                        WHERE i.LeadLocalId = l.LocalId AND i.SyncStatus = 'Pending')))
            """);

        return owners.Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Offene Leads eines Besitzers, fuer die Rueckfrage beim Entfernen.</summary>
    public async Task<int> CountPendingForOwnerAsync(string ownerKey)
    {
        var db = await _databaseService.GetDatabaseAsync();

        return await db.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*) FROM LocalLead
            WHERE OwnerKey = ? AND (SyncStatus = 'PendingUpload' OR SyncStatus = 'PendingUpdate')
            """,
            ownerKey);
    }

    public async Task<int> CountDueImagesAsync(DateTime nowUtc)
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
            FROM LocalLeadImage AS i
            INNER JOIN LocalLead AS l ON l.LocalId = i.LeadLocalId
            WHERE i.SyncStatus = 'Pending'
              AND (i.NextRetryUtc IS NULL OR i.NextRetryUtc <= ?)
              AND l.OwnerKey = ?
              AND (l.SyncStatus = 'PendingUpload'
                   OR l.SyncStatus = 'PendingUpdate'
                   OR l.ServerId IS NOT NULL)
            """,
            nowUtc,
            ownerKey);
    }

    /// <summary>
    /// Zaehler der Startseite fuer den angemeldeten Benutzer.
    /// </summary>
    /// <param name="todayStartUtc">Beginn des heutigen Kalendertags, in UTC.</param>
    /// <param name="tradeFairKey">Die gewaehlte Messe; ohne Messe bleibt ihr Zaehler 0.</param>
    public async Task<HomeLeadStats> GetHomeStatsAsync(DateTime todayStartUtc, string? tradeFairKey)
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return HomeLeadStats.Empty;
        }

        var db = await _databaseService.GetDatabaseAsync();

        var today = await db.ExecuteScalarAsync<int>(LeadStatsSql.CountCapturedSince, ownerKey, todayStartUtc);
        var tradeFair = string.IsNullOrWhiteSpace(tradeFairKey)
            ? 0
            : await db.ExecuteScalarAsync<int>(LeadStatsSql.CountCapturedForTradeFair, ownerKey, tradeFairKey);
        var drafts = await db.ExecuteScalarAsync<int>(LeadStatsSql.CountDrafts, ownerKey);

        return new HomeLeadStats(today, tradeFair, drafts);
    }

    /// <summary>
    /// Offene Leads und Fotos, deren letzter Upload scheiterte, samt dem
    /// juengsten Fehlertext.
    /// </summary>
    public async Task<FailedUploads> GetFailedUploadsAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return FailedUploads.None;
        }

        var db = await _databaseService.GetDatabaseAsync();

        var leads = await db.ExecuteScalarAsync<int>(LeadStatsSql.CountFailedLeads, ownerKey);
        var images = await db.ExecuteScalarAsync<int>(LeadStatsSql.CountFailedImages, ownerKey);

        if (leads == 0 && images == 0)
        {
            return FailedUploads.None;
        }

        var error = await db.ExecuteScalarAsync<string?>(LeadStatsSql.LatestLeadError, ownerKey)
            ?? await db.ExecuteScalarAsync<string?>(LeadStatsSql.LatestImageError, ownerKey);

        return new FailedUploads(new PendingUploadCounts(leads, images), error);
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
              AND OwnerKey LIKE 'id:%' AND OwnerKey <> ?
            """,
            ownerKey);
    }

    /// <summary>
    /// Zeigt nur an, ob lokale Altdaten ohne verlässliche Konto-ID existieren.
    /// </summary>
    public async Task<bool> HasUnassignedDataAsync()
    {
        var ownerKey = await _authSessionService.GetOwnerKeyAsync();

        if (ownerKey is null)
        {
            return false;
        }

        var db = await _databaseService.GetDatabaseAsync();

        return await db.ExecuteScalarAsync<int>(
            """
            SELECT EXISTS (SELECT 1 FROM LocalLead WHERE OwnerKey IS NULL OR OwnerKey NOT LIKE 'id:%')
                OR EXISTS (SELECT 1 FROM LocalSyncHistory WHERE OwnerKey IS NULL OR OwnerKey NOT LIKE 'id:%')
            """) != 0;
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
