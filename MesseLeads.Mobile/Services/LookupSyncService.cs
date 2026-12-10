using System.Net.Http.Headers;
using System.Text.Json;
using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Dtos;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

public sealed class LookupSyncService
{
    private const string TradeFairGroup = "TradeFair";
    private const string GroupsSyncedKey = "lookup_groups_synced";
    private const string RequiredLeadFieldsKey = "required_lead_fields";

    private static readonly JsonSerializerOptions SerializerOptions =
        new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _client;
    private readonly LocalDatabaseService _database;
    private readonly SemaphoreSlim _downloadLock = new(1, 1);
    private readonly SemaphoreSlim _requiredFieldsDownloadLock = new(1, 1);

    private readonly ISecureStore _secureStore;
    private readonly IPreferenceStore _preferences;

    public LookupSyncService(
        HttpClient client,
        LocalDatabaseService database,
        ISecureStore secureStore,
        IPreferenceStore preferences)
    {
        _client = client;
        _database = database;
        _secureStore = secureStore;
        _preferences = preferences;
    }

    public async Task<int> DownloadAsync(CancellationToken cancellationToken = default)
    {
        await _downloadLock.WaitAsync(cancellationToken);

        try
        {
            return await DownloadCoreAsync(cancellationToken);
        }
        finally
        {
            _downloadLock.Release();
        }
    }

    private async Task<int> DownloadCoreAsync(CancellationToken cancellationToken)
    {
        var itemsRaw = await GetAsync("api/mobile/config/lookups", cancellationToken);

        var items = JsonSerializer.Deserialize<List<MobileLookupItemDto>>(
            itemsRaw,
            SerializerOptions);

        if (items is null)
        {
            return 0;
        }

        var groups = await DownloadGroupsAsync(cancellationToken);
        await TryRefreshRequiredLeadFieldsAsync(cancellationToken);

        var db = await _database.GetDatabaseAsync();

        // Die Messen liegen in derselben Tabelle, kommen aber ueber einen
        // eigenen Abruf (TradeFairSelectionService). Liefert dieser Abruf keine
        // mit, duerfen sie hier nicht mit weggeloescht werden - sonst waere die
        // Messeliste ohne Netz danach leer.
        var includesTradeFairs = items.Any(x => x.Group == TradeFairGroup);

        await db.RunInTransactionAsync(connection =>
        {
            if (includesTradeFairs)
            {
                connection.DeleteAll<LocalLookupItem>();
            }
            else
            {
                connection.Execute("DELETE FROM LocalLookupItem WHERE [Group] <> ?", TradeFairGroup);
            }

            foreach (var item in items)
            {
                connection.Insert(new LocalLookupItem
                {
                    TradeFairKey = item.TradeFairKey,
                    Group = item.Group,
                    Key = item.Key,
                    Label = item.Label,
                    LabelEn = item.LabelEn,
                    SortOrder = item.SortOrder,
                    StartDate = LocalLookupItem.ToStoredDate(item.StartDate),
                    EndDate = LocalLookupItem.ToStoredDate(item.EndDate),
                    Description = item.Description,
                    DescriptionEn = item.DescriptionEn,
                    FieldType = item.FieldType,
                    IsRequired = item.IsRequired,
                    Options = LocalLookupItem.JoinOptions(item.Options),
                    OptionsEn = LocalLookupItem.JoinOptionsKeepEmpty(item.OptionsEn),
                    OptionA = item.OptionA,
                    OptionAEn = item.OptionAEn,
                    OptionB = item.OptionB,
                    OptionBEn = item.OptionBEn,
                    UpdatedUtc = DateTime.UtcNow
                });
            }

            if (groups is null)
            {
                return;
            }

            connection.DeleteAll<LocalLookupGroup>();

            foreach (var group in groups)
            {
                connection.Insert(new LocalLookupGroup
                {
                    TradeFairKey = group.TradeFairKey,
                    Key = group.Key,
                    Label = group.Label,
                    LabelEn = group.LabelEn,
                    SortOrder = group.SortOrder,
                    Description = group.Description,
                    DescriptionEn = group.DescriptionEn,
                    IsSingleSelection = group.IsSingleSelection,
                    IsRequired = group.IsRequired,
                    UpdatedUtc = DateTime.UtcNow
                });
            }
        });

        if (groups is not null)
        {
            // Ab jetzt sind die Bereiche des Servers maßgeblich - auch wenn er keine mehr liefert.
            _preferences.SetBool(GroupsSyncedKey, true);
        }

        return items.Count;
    }

    public LeadRequiredFields? GetCachedRequiredLeadFields()
    {
        try
        {
            return LeadRequiredFields.Parse(_preferences.GetString(RequiredLeadFieldsKey));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<LeadRequiredFields?> TryRefreshRequiredLeadFieldsAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            await _requiredFieldsDownloadLock.WaitAsync(timeout.Token);
            try
            {
                var raw = await GetAsync("api/mobile/config/required-lead-fields", timeout.Token);
                var fields = LeadRequiredFields.Parse(raw);
                if (fields is not null)
                {
                    _preferences.SetString(RequiredLeadFieldsKey, raw);
                }

                return fields;
            }
            finally
            {
                _requiredFieldsDownloadLock.Release();
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
                                   ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // Bei einem fehlgeschlagenen Abruf bleibt der zuletzt geladene Stand erhalten.
            return null;
        }
    }

    // Ein Server ohne diesen Endpunkt darf die Stammdaten-Synchronisation nicht scheitern lassen;
    // in dem Fall bleiben die zuletzt bekannten Bereiche erhalten.
    private async Task<List<MobileLookupGroupDto>?> DownloadGroupsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var raw = await GetAsync("api/mobile/config/lookup-groups", cancellationToken);

            return JsonSerializer.Deserialize<List<MobileLookupGroupDto>>(raw, SerializerOptions);
        }
        catch
        {
            return null;
        }
    }

    private async Task<string> GetAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        var token = await _secureStore.GetAsync("auth_token");

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var httpResponse = await _client.SendAsync(request, cancellationToken);
        var raw = await httpResponse.Content.ReadAsStringAsync(cancellationToken);

        if (!httpResponse.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"HTTP {(int)httpResponse.StatusCode}: {raw}", null, httpResponse.StatusCode);
        }

        return raw;
    }

    public async Task<List<LocalLookupItem>> GetAllAsync()
    {
        var db = await _database.GetDatabaseAsync();

        return await db.Table<LocalLookupItem>()
            .OrderBy(x => x.Group)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.Label)
            .ToListAsync();
    }

    public async Task<List<LocalLookupItem>> GetByGroupAsync(string group, string? tradeFairKey = null)
    {
        var db = await _database.GetDatabaseAsync();

        return await db.Table<LocalLookupItem>()
            .Where(x => x.Group == group && x.TradeFairKey == tradeFairKey)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Label)
            .ToListAsync();
    }

    public async Task<List<LocalLookupGroup>> GetGroupsAsync(string? tradeFairKey = null)
    {
        var db = await _database.GetDatabaseAsync();

        var groups = await db.Table<LocalLookupGroup>()
            .Where(x => x.TradeFairKey == tradeFairKey)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Label)
            .ToListAsync();

        if (groups.Count > 0 || _preferences.GetBool(GroupsSyncedKey, false))
        {
            return groups;
        }

        // Gerät wurde aktualisiert, bevor der Server den Bereichs-Endpunkt kannte:
        // Bereiche aus den bereits vorhandenen Einträgen der Messe ableiten, damit offline nichts verloren geht.
        var items = await GetAllAsync();

        return items
            .Where(x => x.Group != TradeFairGroup && x.TradeFairKey == tradeFairKey)
            .GroupBy(x => x.Group)
            .Select(group => new LocalLookupGroup { TradeFairKey = tradeFairKey, Key = group.Key, Label = group.Key })
            .ToList();
    }

    public async Task<int> CountAsync()
    {
        var db = await _database.GetDatabaseAsync();

        return await db.Table<LocalLookupItem>().CountAsync();
    }
}
