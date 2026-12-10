using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Dtos;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

public sealed class TradeFairSelectionService
{
    private const string SelectedTradeFairKey = "selected_trade_fair_key";
    private const string SelectedTradeFairLabel = "selected_trade_fair_label";
    private const string SelectedTradeFairLabelEn = "selected_trade_fair_label_en";
    private const string SelectedTradeFairStartDate = "selected_trade_fair_start_date";
    private const string SelectedTradeFairEndDate = "selected_trade_fair_end_date";
    private const string TradeFairGroup = "TradeFair";

    private readonly HttpClient _client;
    private readonly LocalDatabaseService _database;

    private readonly ISecureStore _secureStore;

    public TradeFairSelectionService(HttpClient client, LocalDatabaseService database, ISecureStore secureStore)
    {
        _client = client;
        _database = database;
        _secureStore = secureStore;
    }

    public async Task<bool> HasSelectionAsync()
    {
        var key = await _secureStore.GetAsync(SelectedTradeFairKey);
        var label = await _secureStore.GetAsync(SelectedTradeFairLabel);

        return !string.IsNullOrWhiteSpace(key) &&
               !string.IsNullOrWhiteSpace(label);
    }

    public async Task<TradeFairSelection?> GetSelectedAsync()
    {
        var key = await _secureStore.GetAsync(SelectedTradeFairKey);
        var label = await _secureStore.GetAsync(SelectedTradeFairLabel);

        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        var selection = new TradeFairSelection
        {
            Key = key,
            Label = label,
            LabelEn = await _secureStore.GetAsync(SelectedTradeFairLabelEn),
            StartDate = ParseDate(await _secureStore.GetAsync(SelectedTradeFairStartDate)),
            EndDate = ParseDate(await _secureStore.GetAsync(SelectedTradeFairEndDate))
        };

        // Der Zeitraum kann am Server nachgetragen worden sein, nachdem die
        // Messe hier gewaehlt wurde. Die Stammdaten sind daher massgeblich,
        // der gemerkte Wert nur Rueckfall, solange nichts abgeglichen wurde.
        var stored = await FindLocalAsync(key);

        if (stored?.StartDate is not null)
        {
            selection.StartDate = LocalLookupItem.ToDateOnly(stored.StartDate);
            selection.EndDate = LocalLookupItem.ToDateOnly(stored.EndDate);
        }

        return selection;
    }

    private async Task<LocalLookupItem?> FindLocalAsync(string key)
    {
        var db = await _database.GetDatabaseAsync();

        return await db.Table<LocalLookupItem>()
            .Where(x => x.Group == TradeFairGroup && x.Key == key)
            .FirstOrDefaultAsync();
    }

    public async Task SaveSelectionAsync(TradeFairSelection selection)
    {
        if (string.IsNullOrWhiteSpace(selection.Key) ||
            string.IsNullOrWhiteSpace(selection.Label))
        {
            throw new InvalidOperationException(
                LocalizationService.Current.Get("TradeFair_PleaseSelect"));
        }

        await _secureStore.SetAsync(SelectedTradeFairKey, selection.Key);
        await _secureStore.SetAsync(SelectedTradeFairLabel, selection.Label);

        // Leer gepflegt: der alte Wert darf nicht stehen bleiben, sonst zeigt
        // die englische Oberflaeche den Namen einer frueheren Messe.
        await _secureStore.SetAsync(SelectedTradeFairLabelEn, selection.LabelEn ?? "");

        // Aus demselben Grund auch den Zeitraum immer mitschreiben: sonst
        // zoege der Messetag den Zeitraum der zuvor gewaehlten Messe heran.
        await _secureStore.SetAsync(SelectedTradeFairStartDate, FormatDate(selection.StartDate));
        await _secureStore.SetAsync(SelectedTradeFairEndDate, FormatDate(selection.EndDate));
    }

    private static string FormatDate(DateOnly? value) =>
        value?.ToString("yyyy-MM-dd") ?? "";

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParse(value, CultureInfo.InvariantCulture, out var date) ? date : null;

    public async Task<List<TradeFairSelection>> GetLocalTradeFairsAsync()
    {
        var db = await _database.GetDatabaseAsync();

        var items = await db.Table<LocalLookupItem>()
            .Where(x => x.Group == TradeFairGroup)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Label)
            .ToListAsync();

        return items.Select(ToSelection).ToList();
    }

    public async Task<List<TradeFairSelection>> DownloadTradeFairsAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "api/mobile/config/trade-fairs");

        var token = await _secureStore.GetAsync("auth_token");

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await _client.SendAsync(request, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: {raw}");
        }

        var items = JsonSerializer.Deserialize<List<MobileLookupItemDto>>(
            raw,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

        var db = await _database.GetDatabaseAsync();

        await db.RunInTransactionAsync(connection =>
        {
            connection.Execute("DELETE FROM LocalLookupItem WHERE [Group] = ?", TradeFairGroup);

            foreach (var item in items)
            {
                connection.Insert(new LocalLookupItem
                {
                    Group = TradeFairGroup,
                    Key = item.Key,
                    Label = item.Label,
                    LabelEn = item.LabelEn,
                    SortOrder = item.SortOrder,
                    StartDate = LocalLookupItem.ToStoredDate(item.StartDate),
                    EndDate = LocalLookupItem.ToStoredDate(item.EndDate),
                    Description = item.Description,
                    DescriptionEn = item.DescriptionEn,
                    UpdatedUtc = DateTime.UtcNow
                });
            }
        });

        return items.Select(x => new TradeFairSelection
        {
            Key = x.Key,
            Label = x.Label,
            LabelEn = x.LabelEn,
            StartDate = x.StartDate,
            EndDate = x.EndDate
        }).ToList();
    }

    public async Task<List<TradeFairSelection>> EnsureTradeFairsAvailableAsync(CancellationToken cancellationToken = default)
    {
        var local = await GetLocalTradeFairsAsync();

        if (local.Count > 0)
        {
            return local;
        }

        return await DownloadTradeFairsAsync(cancellationToken);
    }

    public async Task<string> GetSelectedLabelOrFallbackAsync()
    {
        var selected = await GetSelectedAsync();
        return selected?.DisplayLabel ?? LocalizationService.Current.Get("TradeFair_Select");
    }

    private static TradeFairSelection ToSelection(LocalLookupItem item)
    {
        return new TradeFairSelection
        {
            Key = item.Key,
            Label = item.Label,
            LabelEn = item.LabelEn,
            StartDate = LocalLookupItem.ToDateOnly(item.StartDate),
            EndDate = LocalLookupItem.ToDateOnly(item.EndDate)
        };
    }
}
