using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MesseLeads.Mobile.Dtos;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

public sealed class LeadSyncService
{
    private readonly HttpClient _client;
    private readonly LocalLeadService _localLeadService;
    private readonly LocalLeadImageService _imageService;
    private readonly SyncHistoryService _syncHistoryService;
    private readonly TradeFairSelectionService _tradeFairSelectionService;
    private readonly AuthSessionService _authSessionService;
    private readonly LookupSyncService _lookupSyncService;

    /// <summary>
    /// Laesst immer nur einen Lauf zur Zeit zu.
    /// </summary>
    /// <remarks>
    /// Laeufe starten von vielen Stellen: Startseite, Sync-Seite, "Erneut
    /// versuchen", nach dem Speichern eines Leads und automatisch. Ohne Sperre
    /// liefen zwei davon parallel, schickten denselben Lead und dasselbe Foto
    /// doppelt, und der eine Lauf markierte ein Foto als fehlend, dessen Datei
    /// der andere nach dem Upload schon geloescht hatte. Ein zweiter Aufrufer
    /// wartet deshalb, bis der laufende fertig ist, und arbeitet dann den
    /// aktuellen Stand ab.
    /// </remarks>
    private readonly SemaphoreSlim _runGate = new(1, 1);

    /// <summary>Ob gerade ein Lauf arbeitet.</summary>
    public bool IsRunning => _runGate.CurrentCount == 0;

    /// <summary>Meldungen dieses Dienstes in der aktiven Sprache.</summary>
    private static LocalizationService Text => LocalizationService.Current;

    private readonly ISecureStore _secureStore;
    private readonly INetworkState _network;
    private readonly AppUpdateService _appUpdateService;

    public LeadSyncService(
        HttpClient client,
        LocalLeadService localLeadService,
        LocalLeadImageService imageService,
        SyncHistoryService syncHistoryService,
        TradeFairSelectionService tradeFairSelectionService,
        AuthSessionService authSessionService,
        LookupSyncService lookupSyncService,
        ISecureStore secureStore,
        INetworkState network,
        AppUpdateService appUpdateService)
    {
        _appUpdateService = appUpdateService;
        _secureStore = secureStore;
        _network = network;
        _client = client;
        _localLeadService = localLeadService;
        _imageService = imageService;
        _syncHistoryService = syncHistoryService;
        _tradeFairSelectionService = tradeFairSelectionService;
        _authSessionService = authSessionService;
        _lookupSyncService = lookupSyncService;
    }

    public Task<LeadSyncResult> SyncPendingAsync(CancellationToken cancellationToken = default)
    {
        return SyncPendingAsync(LeadSyncTrigger.Manual, cancellationToken: cancellationToken);
    }

    /// <param name="automatic">
    /// Bei <c>true</c> bleiben Leads aussen vor, deren Wartezeit nach einem
    /// Fehlschlag noch laeuft. Was der Benutzer selbst anstoesst, geht immer
    /// sofort raus.
    /// </param>
    public Task<LeadSyncResult> SyncPendingAsync(
        string trigger,
        IProgress<LeadSyncProgress>? progress = null,
        bool automatic = false,
        CancellationToken cancellationToken = default)
    {
        return RunAsync(
            trigger,
            (state, ct) => SyncPendingCoreAsync(state, progress, automatic, ct),
            cancellationToken);
    }

    /// <summary>
    /// Laedt einen einzelnen Lead samt seiner Fotos hoch.
    /// </summary>
    /// <remarks>
    /// Fuer "Erneut versuchen" an einem fehlgeschlagenen Entwurf. Ein
    /// vollstaendiger Lauf wuerde dort alles andere mitnehmen, der Benutzer
    /// meint aber genau diesen einen Lead - und will wissen, ob es bei ihm
    /// geklappt hat, nicht ob der Lauf insgesamt durchging.
    /// </remarks>
    public Task<LeadSyncResult> SyncLeadAsync(
        Guid localLeadId,
        IProgress<LeadSyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return RunAsync(
            LeadSyncTrigger.SingleLead,
            (state, ct) => SyncLeadCoreAsync(localLeadId, state, progress, ct),
            cancellationToken);
    }

    /// <summary>
    /// Laedt die offenen Leads eines anderen Benutzers dieses Geraets hoch,
    /// mit dessen eigenem Sitzungs-Token.
    /// </summary>
    /// <remarks>
    /// Fuer geteilte Geraete. Der Lauf erscheint weder im Verlauf noch in der
    /// Anzeige des Angemeldeten - es sind nicht seine Leads. Fehler landen
    /// wie immer am Lead selbst und bekommen die uebliche Wartezeit.
    /// </remarks>
    public async Task<LeadSyncResult> SyncOwnerInBackgroundAsync(
        string ownerKey,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (_appUpdateService.BlocksUploads)
        {
            return new SyncRunState().ToResult(false, Text.Get("Update_UploadBlocked"));
        }

        await _runGate.WaitAsync(cancellationToken);

        var state = new SyncRunState();

        try
        {
            var pending = await _localLeadService.GetPendingSyncForOwnerAsync(ownerKey, respectBackoff: true);
            state.LeadTotal = pending.Count;

            var uploadedLeadIds = new HashSet<Guid>();
            var abort = await UploadLeadsAsync(
                pending,
                token,
                state,
                uploadedLeadIds,
                progress: null,
                cancellationToken);

            if (abort == SyncAbortReason.None)
            {
                abort = await UploadRemainingImagesAsync(
                    token,
                    state,
                    uploadedLeadIds,
                    progress: null,
                    automatic: true,
                    cancellationToken,
                    ownerKey);
            }

            return BuildResult(state, abort);
        }
        catch (Exception ex)
        {
            return state.ToResult(false, Text.Format("Sync_FailedFormatLong", ex.Message));
        }
        finally
        {
            await CleanUpImagesAsync();
            _runGate.Release();
        }
    }

    /// <summary>
    /// Klammert jeden Lauf: Ergebnis sichern, protokollieren, Zeitstempel.
    /// </summary>
    private async Task<LeadSyncResult> RunAsync(
        string trigger,
        Func<SyncRunState, CancellationToken, Task<LeadSyncResult>> core,
        CancellationToken cancellationToken)
    {
        // Unter dem Mindest-Build ruht der Upload, bis Intune das Update
        // installiert hat. Die Leads bleiben unveraendert offen; der Lauf
        // landet bewusst nicht im Verlauf, sonst stuende dort bei jedem
        // automatischen Versuch ein Fehlschlag.
        if (_appUpdateService.BlocksUploads)
        {
            return new SyncRunState().ToResult(false, Text.Get("Update_UploadBlocked"));
        }

        try
        {
            await _runGate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new SyncRunState().ToResult(false, Text.Get("Sync_Cancelled"));
        }

        try
        {
            var result = await RunExclusiveAsync(trigger, core, cancellationToken);
            await CleanUpImagesAsync();
            return result;
        }
        finally
        {
            _runGate.Release();
        }
    }

    /// <summary>
    /// Raeumt nach einem Lauf verwaiste Fotos weg.
    /// </summary>
    /// <remarks>
    /// Innerhalb der Sperre, damit kein Upload gleichzeitig auf eine Datei
    /// zugreift. Scheitert still - das Aufraeumen darf keinen Lauf verderben.
    /// </remarks>
    private async Task CleanUpImagesAsync()
    {
        try
        {
            await _imageService.CleanUpOrphansAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Aufraeumen der Fotos fehlgeschlagen: " + ex);
        }
    }

    private async Task<LeadSyncResult> RunExclusiveAsync(
        string trigger,
        Func<SyncRunState, CancellationToken, Task<LeadSyncResult>> core,
        CancellationToken cancellationToken)
    {
        var startedUtc = DateTime.UtcNow;
        var state = new SyncRunState();
        LeadSyncResult result;

        try
        {
            result = await core(state, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Der Benutzer hat abgebrochen. Das ist kein Fehler am Lead, also
            // bekommt auch keiner einen Fehlervermerk angehaengt.
            result = state.ToResult(false, BuildAbortMessage(state, SyncAbortReason.Cancelled));
        }
        catch (Exception ex)
        {
            // Die bis hierhin uebertragenen Leads liegen wirklich auf dem
            // Server. Ein Ergebnis ohne ihre Zahlen wuerde den Verlauf
            // faelschen - ein geglueckter Lauf stuende dort als Totalausfall.
            //
            // Der Fehlerzaehler bleibt dabei unberuehrt: Er zaehlt Leads, an
            // denen etwas scheiterte. Eine Ausnahme auf Laufebene gehoert
            // keinem Lead, und hochgezaehlt stuende im Verlauf ein Fehler
            // mehr, als es Leads gab. Dass der Lauf misslang, steht ohnehin
            // im Erfolgskennzeichen - und nur daran haengt die Anzeige.
            result = state.ToResult(
                false,
                state.LeadSynced + state.ImageSynced > 0
                    ? Text.Format(
                        "Sync_CancelledAfterFormat", state.LeadSynced, state.ImageSynced, ex.Message)
                    : Text.Format("Sync_FailedFormatLong", ex.Message));
        }

        // Ein geglueckter Lauf ohne uebertragene Leads und Fotos hat nichts
        // bewirkt und gehoert nicht in den Verlauf. Siehe
        // <see cref="SyncRunLog.ShouldRecord"/> fuer die Begruendung.
        if (SyncRunLog.ShouldRecord(
                result.Success,
                result.Synced,
                result.ImageSynced,
                result.Failed,
                result.ImageFailed))
        {
            await _syncHistoryService.AddAsync(
                startedUtc,
                DateTime.UtcNow,
                result,
                trigger);
        }

        // Hier statt beim Aufrufer: Die Sync-Seite hatte den Zeitstempel nie
        // geschrieben, weshalb die Startseite nach einem Lauf von dort weiter
        // den alten Stand zeigte.
        if (result.Success)
        {
            await _authSessionService.SetLastSyncUtcAsync(DateTime.UtcNow);
        }

        return result;
    }

    private async Task<LeadSyncResult> SyncPendingCoreAsync(
        SyncRunState state,
        IProgress<LeadSyncProgress>? progress,
        bool automatic,
        CancellationToken cancellationToken)
    {
        var token = await _secureStore.GetAsync("auth_token");

        if (string.IsNullOrWhiteSpace(token))
        {
            return state.ToResult(false, Text.Get("Sync_NoToken"));
        }

        if (!await HasNetworkAsync())
        {
            return state.ToResult(false, BuildAbortMessage(state, SyncAbortReason.NoConnection));
        }

        var pending = await _localLeadService.GetPendingSyncAsync(automatic);
        state.LeadTotal = pending.Count;

        var uploadedLeadIds = new HashSet<Guid>();

        var abort = await UploadLeadsAsync(
            pending,
            token,
            state,
            uploadedLeadIds,
            progress,
            cancellationToken);

        if (abort == SyncAbortReason.None)
        {
            abort = await UploadRemainingImagesAsync(
                token,
                state,
                uploadedLeadIds,
                progress,
                automatic,
                cancellationToken);
        }

        return BuildResult(state, abort);
    }

    private async Task<LeadSyncResult> SyncLeadCoreAsync(
        Guid localLeadId,
        SyncRunState state,
        IProgress<LeadSyncProgress>? progress,
        CancellationToken cancellationToken)
    {
        var token = await _secureStore.GetAsync("auth_token");

        if (string.IsNullOrWhiteSpace(token))
        {
            return state.ToResult(false, Text.Get("Sync_NoToken"));
        }

        if (!await HasNetworkAsync())
        {
            return state.ToResult(false, BuildAbortMessage(state, SyncAbortReason.NoConnection));
        }

        var lead = await _localLeadService.GetAsync(localLeadId);

        if (lead is null)
        {
            return state.ToResult(false, Text.Get("Sync_LeadNotFound"));
        }

        // Inzwischen von einem anderen Lauf uebertragen, oder noch gar nicht
        // abgeschlossen: Dann gibt es hier nichts zu senden. Ein erneuter
        // Upload eines fertigen Leads wuerde ihn nur doppelt schicken.
        if (lead.SyncStatus is not ("PendingUpload" or "PendingUpdate"))
        {
            return BuildResult(state, SyncAbortReason.None);
        }

        state.LeadTotal = 1;

        var abort = await UploadLeadsAsync(
            [lead],
            token,
            state,
            uploadedLeadIds: null,
            progress,
            cancellationToken);

        return BuildResult(state, abort);
    }

    private async Task<SyncAbortReason> UploadLeadsAsync(
        IReadOnlyList<LocalLead> leads,
        string token,
        SyncRunState state,
        HashSet<Guid>? uploadedLeadIds,
        IProgress<LeadSyncProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (leads.Count == 0)
        {
            return SyncAbortReason.None;
        }

        // Vor dem Upload gelten die aktuellen Serverregeln, auch für offline erfasste Leads.
        //
        // Scheitert allein diese Abfrage - im Messe-WLAN der Normalfall, sie hat
        // nur fünf Sekunden -, dann gilt der zuletzt geholte Stand weiter. Sonst
        // bliebe der ganze Lauf stehen, obwohl die Leitung für die Uploads
        // gereicht hätte. Gesperrt wird erst, wenn noch nie ein Stand ankam:
        // ungeprüft geht kein Lead raus.
        var requiredFields = await _lookupSyncService.TryRefreshRequiredLeadFieldsAsync(cancellationToken)
            ?? _lookupSyncService.GetCachedRequiredLeadFields()
            ?? throw new InvalidOperationException(Text.Get("Wizard_RequiredFieldsUnavailable"));

        for (var index = 0; index < leads.Count; index++)
        {
            // Zwischen zwei Aufrufen gibt es sonst keinen Punkt, an dem ein
            // Abbruch greift - der Token wirkt nur waehrend eines Aufrufs.
            if (cancellationToken.IsCancellationRequested)
            {
                return SyncAbortReason.Cancelled;
            }

            var lead = leads[index];
            var title = LeadDisplay.BuildTitle(lead);

            // Ab hier war der Lead im Lauf - ob er durchgeht oder nicht. Nur so
            // fuehrt der Verlaufseintrag spaeter auch zu dem Lead, an dem es
            // gehakt hat.
            state.Touch(lead.LocalId);

            progress?.Report(new LeadSyncProgress
            {
                Text = LeadSyncService.Text.Format(
                    "Sync_LeadProgressFormat", index + 1, leads.Count, title),
                Current = index,
                Total = leads.Count
            });

            try
            {
                var missing = requiredFields.FindMissing(lead);
                var leadResult = missing.Count == 0
                    ? await UploadLeadAsync(lead, token, cancellationToken)
                    : new MobileLeadUploadResponse
                    {
                        Error = LeadRequiredFields.FormatMissing(Text.Language, missing)
                    };

                if (!leadResult.Success || leadResult.ServerId is null)
                {
                    var error = leadResult.Error ?? Text.Get("Sync_UploadFailed");
                    state.LeadFailed++;
                    await _localLeadService.MarkSyncFailedAsync(lead, error);
                    state.Errors.Add(new LeadSyncError
                    {
                        LeadLocalId = lead.LocalId,
                        Title = title,
                        Message = error
                    });
                    continue;
                }

                lead.TradeFairKey = leadResult.TradeFairKey ?? lead.TradeFairKey;
                lead.TradeFair = leadResult.TradeFair ?? lead.TradeFair;
                await _localLeadService.MarkSyncedAsync(lead, leadResult.ServerId.Value);
                state.LeadSynced++;
                uploadedLeadIds?.Add(lead.LocalId);

                var leadIndex = index;
                var images = await _imageService.GetPendingUploadForLeadAsync(lead.LocalId);

                await UploadImagesForLeadAsync(
                    lead,
                    token,
                    state,
                    title,
                    images,
                    text => progress?.Report(new LeadSyncProgress
                    {
                        Text = text,
                        Current = leadIndex,
                        Total = leads.Count
                    }),
                    cancellationToken);
            }
            catch (SessionExpiredException)
            {
                // Der Rest des Laufs wuerde genauso scheitern. Abbrechen, ohne die
                // Leads als fehlgeschlagen zu markieren - sie bleiben unveraendert
                // offen und gehen nach der naechsten Anmeldung regulaer raus.
                return SyncAbortReason.SessionExpired;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return SyncAbortReason.Cancelled;
            }
            catch (Exception ex) when (SyncFailure.IsConnectionFailure(ex, cancellationToken))
            {
                // Am Lead liegt es nicht. Wuerde er trotzdem als fehlgeschlagen
                // vermerkt, zaehlte ein Funkloch jeden offenen Lead einmal hoch
                // und haengte ihm einen Fehler an, der nichts mit seinen Daten
                // zu tun hat. Ausserdem laeuft so nicht jeder weitere Lead
                // nacheinander in dieselbe Zeitueberschreitung.
                return SyncAbortReason.NoConnection;
            }
            catch (Exception ex)
            {
                state.LeadFailed++;
                await _localLeadService.MarkSyncFailedAsync(lead, ex.Message);
                state.Errors.Add(new LeadSyncError
                {
                    LeadLocalId = lead.LocalId,
                    Title = title,
                    Message = ex.Message
                });
            }
        }

        progress?.Report(new LeadSyncProgress
        {
            Text = LeadSyncService.Text.Get("Sync_LeadsTransferred"),
            Current = leads.Count,
            Total = leads.Count
        });

        return SyncAbortReason.None;
    }

    /// <summary>
    /// Zweiter Durchgang fuer Fotos, deren Lead schon frueher hochgeladen wurde.
    /// </summary>
    private async Task<SyncAbortReason> UploadRemainingImagesAsync(
        string token,
        SyncRunState state,
        HashSet<Guid> uploadedLeadIds,
        IProgress<LeadSyncProgress>? progress,
        bool automatic,
        CancellationToken cancellationToken,
        string? ownerKey = null)
    {
        // Eine Abfrage fuer alle offenen Fotos statt einer je Lead. Vorher lief
        // hier eine Schleife ueber saemtliche Leads des Benutzers, die fuer
        // jeden einzeln nachsah - bei 300 Leads 300 Datenbankabfragen pro Lauf,
        // nahezu immer ergebnislos.
        //
        // Automatische Laeufe lassen Fotos aus, deren Wartezeit nach einem
        // Fehlschlag noch laeuft - wie bei den Leads.
        var pendingImages = automatic
            ? await _imageService.GetDueForUploadAsync(DateTime.UtcNow)
            : await _imageService.GetPendingUploadAsync();

        if (pendingImages.Count == 0)
        {
            return SyncAbortReason.None;
        }

        // Die Fotoabfrage kennt keinen Besitzer, die Leadabfrage schon. Ueber
        // diese Zuordnung bleibt die Abgrenzung auf geteilten Geraeten erhalten.
        var ownLeads = (ownerKey is null
                ? await _localLeadService.GetAllAsync()
                : await _localLeadService.GetAllForOwnerAsync(ownerKey))
            .Where(x => x.ServerId is not null)
            .ToDictionary(x => x.LocalId);

        var groups = pendingImages
            .Where(x => !uploadedLeadIds.Contains(x.LeadLocalId) &&
                        ownLeads.ContainsKey(x.LeadLocalId))
            .GroupBy(x => x.LeadLocalId)
            .ToList();

        foreach (var group in groups)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return SyncAbortReason.Cancelled;
            }

            var lead = ownLeads[group.Key];
            var title = LeadDisplay.BuildTitle(lead);

            try
            {
                await UploadImagesForLeadAsync(
                    lead,
                    token,
                    state,
                    title,
                    group.OrderBy(x => x.CreatedUtc).ToList(),
                    text => progress?.Report(new LeadSyncProgress
                    {
                        Text = text,
                        Current = state.LeadTotal,
                        Total = state.LeadTotal
                    }),
                    cancellationToken);
            }
            catch (SessionExpiredException)
            {
                return SyncAbortReason.SessionExpired;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return SyncAbortReason.Cancelled;
            }
            catch (Exception ex) when (SyncFailure.IsConnectionFailure(ex, cancellationToken))
            {
                return SyncAbortReason.NoConnection;
            }
            catch (Exception ex)
            {
                // Ein einzelner Lead darf den Durchlauf nicht beenden, sonst
                // bliebe die Arbeit aller folgenden liegen.
                state.ImageFailed++;
                state.Errors.Add(new LeadSyncError
                {
                    LeadLocalId = lead.LocalId,
                    Title = title,
                    Message = Text.Format("Sync_PhotosPrefixFormat", ex.Message)
                });
            }
        }

        return SyncAbortReason.None;
    }

    private static LeadSyncResult BuildResult(SyncRunState state, SyncAbortReason abort)
    {
        if (abort != SyncAbortReason.None)
        {
            return state.ToResult(false, BuildAbortMessage(state, abort));
        }

        var totalFailures = state.LeadFailed + state.ImageFailed;

        return state.ToResult(
            totalFailures == 0,
            BuildSyncMessage(state.LeadSynced, state.ImageSynced, totalFailures, state.Errors));
    }

    private static string BuildAbortMessage(SyncRunState state, SyncAbortReason abort)
    {
        var done = state.LeadSynced + state.ImageSynced > 0
            ? Text.Format("Sync_DoneSoFarFormat", state.LeadSynced, state.ImageSynced)
            : "";

        return abort switch
        {
            SyncAbortReason.SessionExpired => Text.Format("Sync_SessionExpiredFormat", done),

            SyncAbortReason.NoConnection => done.Length > 0
                ? Text.Format("Sync_OfflineAfterFormat", done)
                : Text.Get("Sync_Offline"),

            SyncAbortReason.Cancelled => done.Length > 0
                ? Text.Format("Sync_CancelledAfterDoneFormat", done)
                : Text.Get("Sync_Cancelled"),

            _ => done
        };
    }

    private async Task<MobileLeadUploadResponse> UploadLeadAsync(
        LocalLead lead,
        string token,
        CancellationToken cancellationToken)
    {
        var request = await BuildRequestAsync(lead);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "api/mobile/sync/lead")
        {
            Content = JsonContent.Create(request)
        };

        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _client.SendAsync(httpRequest, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new SessionExpiredException();
        }

        if (!response.IsSuccessStatusCode)
        {
            return new MobileLeadUploadResponse
            {
                Success = false,
                Error = FormatHttpError((int)response.StatusCode, raw)
            };
        }

        return JsonSerializer.Deserialize<MobileLeadUploadResponse>(
            raw,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? new MobileLeadUploadResponse
            {
                Success = false,
                Error = Text.Get("Sync_InvalidServerResponse")
            };
    }

    private async Task UploadImagesForLeadAsync(
        LocalLead lead,
        string token,
        SyncRunState state,
        string leadTitle,
        IReadOnlyList<LocalLeadImage> images,
        Action<string>? report,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < images.Count; index++)
        {
            var image = images[index];

            // Auch ein Lead, von dem nur noch ein Foto offen war, gehoert zu
            // diesem Lauf.
            state.Touch(lead.LocalId);

            report?.Invoke(images.Count == 1
                ? Text.Format("Sync_PhotoProgressFormat", leadTitle)
                : Text.Format("Sync_PhotoProgressCountFormat", index + 1, images.Count, leadTitle));

            // Der Wizard kann ein Foto inzwischen ersetzt oder verworfen haben,
            // etwa nach einer neuen Aufnahme derselben Kartenseite. Dann gibt
            // es nichts mehr zu tun - und vor allem keinen Fehler zu melden.
            var current = await _imageService.GetAsync(image.LocalImageId);

            if (current is null || current.SyncStatus != "Pending")
            {
                continue;
            }

            if (!File.Exists(image.LocalFilePath))
            {
                state.ImageFailed++;
                await _imageService.MarkMissingAsync(image);
                state.Errors.Add(new LeadSyncError
                {
                    LeadLocalId = lead.LocalId,
                    Title = leadTitle,
                    Message = Text.Get("Sync_PhotoFileMissing")
                });
                continue;
            }

            try
            {
                await _imageService.OptimizeExistingImageForUploadAsync(image);

                await using var fileStream = File.OpenRead(image.LocalFilePath);

                using var content = new MultipartFormDataContent();

                content.Add(new StringContent(lead.LocalId.ToString()), "mobileLocalId");
                content.Add(new StringContent(image.LocalImageId.ToString()), "mobileLocalImageId");
                content.Add(new StringContent(image.ImageType), "imageType");

                var fileContent = new StreamContent(fileStream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");

                content.Add(fileContent, "file", Path.GetFileName(image.LocalFilePath));

                using var request = new HttpRequestMessage(HttpMethod.Post, "api/mobile/sync/lead-image")
                {
                    Content = content
                };

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var response = await _client.SendAsync(request, cancellationToken);
                var raw = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    throw new SessionExpiredException();
                }

                if (!response.IsSuccessStatusCode)
                {
                    var httpError = FormatHttpError((int)response.StatusCode, raw);
                    state.ImageFailed++;
                    await _imageService.MarkSyncFailedAsync(image, httpError);
                    state.Errors.Add(new LeadSyncError
                    {
                        LeadLocalId = lead.LocalId,
                        Title = leadTitle,
                        Message = Text.Format("Sync_PhotoPrefixFormat", httpError)
                    });
                    continue;
                }

                var result = JsonSerializer.Deserialize<MobileImageUploadResponse>(
                    raw,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (result?.Success == true && result.ServerImageId is not null)
                {
                    await _imageService.MarkSyncedAsync(image, result.ServerImageId.Value);
                    state.ImageSynced++;
                }
                else
                {
                    var imageError = result?.Error ?? Text.Get("Sync_InvalidServerResponse");
                    state.ImageFailed++;
                    await _imageService.MarkSyncFailedAsync(image, imageError);
                    state.Errors.Add(new LeadSyncError
                    {
                        LeadLocalId = lead.LocalId,
                        Title = leadTitle,
                        Message = Text.Format("Sync_PhotoPrefixFormat", imageError)
                    });
                }
            }
            catch (SessionExpiredException)
            {
                // Nach oben durchreichen: Der gesamte Lauf wird abgebrochen.
                throw;
            }
            catch (Exception ex) when (SyncFailure.IsConnectionFailure(ex, cancellationToken))
            {
                // Ebenfalls durchreichen. Jedes weitere Bild liefe sonst in
                // dieselbe Zeitueberschreitung, und ein Foto von mehreren
                // hundert Kilobyte braucht dafuer am laengsten.
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                state.ImageFailed++;
                await _imageService.MarkSyncFailedAsync(image, ex.Message);
                state.Errors.Add(new LeadSyncError
                {
                    LeadLocalId = lead.LocalId,
                    Title = leadTitle,
                    Message = Text.Format("Sync_PhotoPrefixFormat", ex.Message)
                });
            }
        }
    }

    private async Task<MobileLeadUploadRequest> BuildRequestAsync(LocalLead lead)
    {
        var deviceId = await _secureStore.GetAsync("device_id") ?? "";
        var selectedTradeFair = await _tradeFairSelectionService.GetSelectedAsync();
        var createdLocalDate = DateOnly.FromDateTime(
            DateTime.SpecifyKind(lead.CreatedUtc, DateTimeKind.Utc).ToLocalTime());

        // Ein Lead ohne Messe bekommt die gerade gewaehlte nur, wenn er in deren
        // Zeitraum erfasst wurde. Vorher landete ein Lead von letzter Woche
        // still bei der Messe, die heute eingestellt ist.
        var fallbackTradeFair = selectedTradeFair is not null &&
                                selectedTradeFair.CanContain(createdLocalDate)
            ? selectedTradeFair
            : null;
        var tradeFairKey = string.IsNullOrWhiteSpace(lead.TradeFairKey)
            ? fallbackTradeFair?.Key
            : lead.TradeFairKey;
        var tradeFairLabel = string.IsNullOrWhiteSpace(lead.TradeFair)
            ? fallbackTradeFair?.Label
            : lead.TradeFair;
        var selections = DeserializeSelections(lead.SelectionsJson);
        var hasFollowUp = selections.Any(x => x.Group == "FollowUp");

        // Leads aus der Zeit vor dem Messezeitraum - oder von einer Messe, deren
        // Zeitraum erst spaeter gepflegt wurde - haben noch keinen Messetag.
        // Dann aus dem Erfassungsdatum nachrechnen, aber nur, wenn der Lead
        // auch wirklich zur gerade gewaehlten Messe gehoert.
        var visitDayNumber = lead.VisitDayNumber;

        if (visitDayNumber is null &&
            selectedTradeFair is not null &&
            selectedTradeFair.Key == tradeFairKey)
        {
            visitDayNumber = selectedTradeFair.VisitDayNumber(createdLocalDate);
        }

        return new MobileLeadUploadRequest
        {
            MobileLocalId = lead.LocalId,
            DeviceId = deviceId,

            Gender = lead.Gender,
            FirstName = lead.FirstName,
            LastName = lead.LastName,
            Company = lead.Company,
            JobTitle = lead.JobTitle,
            Email = lead.Email,
            Phone = lead.Phone,
            Mobile = lead.Mobile,
            Street = lead.Street,
            ZipCode = lead.ZipCode,
            City = lead.City,
            Country = lead.Country,
            Website = lead.Website,

            TradeFairKey = tradeFairKey,
            TradeFair = tradeFairLabel,
            VisitDay = lead.VisitDay,
            VisitDayNumber = visitDayNumber,
            OwnerUser = lead.OwnerUser,
            WantsNewsletter = lead.WantsNewsletter,
            FollowUpNotes = lead.FollowUpNotes,
            FollowUpAppointment = hasFollowUp ? lead.FollowUpAppointment : null,
            FollowUpAppointmentEnd = hasFollowUp ? lead.FollowUpAppointmentEnd : null,

            Selections = selections
        };
    }

    private static List<MobileLeadSelectionDto> DeserializeSelections(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var selections = JsonSerializer.Deserialize<List<LocalSelection>>(json) ?? [];

            return selections.Select(x => new MobileLeadSelectionDto
            {
                Group = x.Group,
                Key = x.Key,
                Value = x.Value,
                Print = x.Print,
                Digital = x.Digital
            }).ToList();
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Zusammenfassung fuer den Verlauf.
    /// </summary>
    /// <remarks>
    /// Nennt nur noch die betroffenen Leads beim Namen, nicht mehr ihre
    /// gekuerzte Kennung. Mit "Lead a3f2c1d8" konnte niemand etwas anfangen.
    /// Die vollstaendige Liste steht nach dem Lauf auf der Sync-Seite und
    /// haengt dauerhaft am jeweiligen Entwurf.
    /// </remarks>
    private static string BuildSyncMessage(
        int leadSuccessCount,
        int imageSuccessCount,
        int totalFailures,
        IReadOnlyCollection<LeadSyncError> errors)
    {
        var summary = totalFailures == 0
            ? Text.Format("Sync_SummaryOkFormat", leadSuccessCount, imageSuccessCount)
            : Text.Format(
                "Sync_SummaryFailedFormat", leadSuccessCount, imageSuccessCount, totalFailures);

        if (errors.Count == 0)
        {
            return summary;
        }

        var names = errors
            .Select(x => x.Title)
            .Distinct()
            .Take(3)
            .ToList();

        var rest = errors.Select(x => x.Title).Distinct().Count() - names.Count;

        return rest > 0
            ? Text.Format("Sync_AffectedMoreFormat", summary, string.Join(", ", names), rest)
            : Text.Format("Sync_AffectedFormat", summary, string.Join(", ", names));
    }

    private static string TrimForMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Text.Get("Sync_NoServerDetails");
        }

        value = value.ReplaceLineEndings(" ").Trim();

        return value.Length <= 180
            ? value
            : value[..180] + "...";
    }

    private static string FormatHttpError(int statusCode, string raw)
    {
        var message = ExtractProblemDetailsMessage(raw);

        return string.IsNullOrWhiteSpace(message)
            ? $"HTTP {statusCode}: {TrimForMessage(raw)}"
            : $"HTTP {statusCode}: {message}";
    }

    private static string ExtractProblemDetailsMessage(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "";
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            var parts = new List<string>();

            if (root.TryGetProperty("title", out var title) &&
                title.ValueKind == JsonValueKind.String)
            {
                parts.Add(title.GetString() ?? "");
            }

            if (root.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var errorProperty in errors.EnumerateObject())
                {
                    if (errorProperty.Value.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var error in errorProperty.Value.EnumerateArray())
                    {
                        if (error.ValueKind == JsonValueKind.String)
                        {
                            parts.Add(error.GetString() ?? "");
                        }
                    }
                }
            }

            var message = string.Join(" ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));

            return TrimForMessage(message);
        }
        catch
        {
            return "";
        }
    }

    /// <summary>
    /// Ob das Geraet ueberhaupt eine Verbindung meldet.
    /// </summary>
    /// <remarks>
    /// Spart im Funkloch den ganzen Lauf: Ohne diese Pruefung laeuft der erste
    /// Aufruf in die Zeitueberschreitung, und der Benutzer wartet eine Minute
    /// auf eine Auskunft, die sofort zu haben war.
    ///
    /// Die Zusage ist nicht verlaesslich - ein Hotel- oder Messe-WLAN mit
    /// Anmeldeseite meldet ebenfalls "Internet". Deshalb bleibt die Behandlung
    /// von Verbindungsfehlern waehrend des Laufs unveraendert bestehen. Warum
    /// die Abfrage auf dem Hauptthread laeuft, steht bei
    /// <see cref="MauiNetworkState"/>.
    /// </remarks>
    private Task<bool> HasNetworkAsync() => _network.HasInternetAsync();

    private enum SyncAbortReason
    {
        None,
        SessionExpired,
        NoConnection,
        Cancelled
    }

    /// <summary>
    /// Laufende Zaehler eines Synchronisationsdurchlaufs.
    /// </summary>
    /// <remarks>
    /// Liegt bewusst ausserhalb des Durchlaufs: Bricht er mittendrin ab, sind
    /// die bis dahin uebertragenen Leads trotzdem auf dem Server. Der Verlauf
    /// muss sie zeigen, sonst sucht man spaeter nach Leads, die laengst
    /// angekommen sind.
    /// </remarks>
    private sealed class SyncRunState
    {
        public int LeadTotal { get; set; }
        public int LeadSynced { get; set; }
        public int LeadFailed { get; set; }
        public int ImageSynced { get; set; }
        public int ImageFailed { get; set; }

        public List<LeadSyncError> Errors { get; } = [];

        /// <summary>Die Leads, die in diesem Lauf vorkamen.</summary>
        private List<Guid> TouchedLeads { get; } = [];

        public void Touch(Guid localLeadId)
        {
            if (!TouchedLeads.Contains(localLeadId))
            {
                TouchedLeads.Add(localLeadId);
            }
        }

        public LeadSyncResult ToResult(bool success, string message)
        {
            return new LeadSyncResult
            {
                Success = success,
                Total = LeadTotal,
                Synced = LeadSynced,
                Failed = LeadFailed,
                ImageSynced = ImageSynced,
                ImageFailed = ImageFailed,
                Message = message,
                Errors = Errors.ToList(),
                LeadLocalIds = TouchedLeads.ToList()
            };
        }
    }
}

public sealed class LeadSyncResult
{
    public bool Success { get; set; }
    public int Total { get; set; }
    public int Synced { get; set; }
    public int Failed { get; set; }
    public int ImageSynced { get; set; }
    public int ImageFailed { get; set; }
    public string Message { get; set; } = "";

    /// <summary>
    /// Die Fehler dieses Laufs, nach Lead aufgeschluesselt.
    /// </summary>
    /// <remarks>
    /// Nur fuer die Anzeige direkt nach dem Lauf - im Verlauf steht
    /// weiterhin die zusammengefasste Meldung. Dauerhaft haengt ein Fehler am
    /// Lead selbst (<c>LocalLead.LastSyncError</c>) und ist dort auch nach
    /// einem Neustart noch zu sehen.
    /// </remarks>
    public IReadOnlyList<LeadSyncError> Errors { get; set; } = [];

    /// <summary>
    /// Die lokalen Kennungen aller Leads, die in diesem Lauf vorkamen.
    /// </summary>
    /// <remarks>
    /// Haengt am Verlaufseintrag, damit von dort aus der Lead erreichbar ist.
    /// </remarks>
    public IReadOnlyList<Guid> LeadLocalIds { get; set; } = [];
}

/// <summary>
/// Ein Fehler aus einem Synchronisationslauf, benannt und anklickbar.
/// </summary>
public sealed class LeadSyncError
{
    public Guid? LeadLocalId { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }
}

/// <summary>
/// Zwischenstand eines laufenden Durchgangs.
/// </summary>
public sealed class LeadSyncProgress
{
    public required string Text { get; init; }

    public required int Current { get; init; }

    public required int Total { get; init; }

    public double Fraction => Total <= 0
        ? 0d
        : Math.Clamp((double)Current / Total, 0d, 1d);
}
