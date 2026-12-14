#if DEMO
using System.Net;
using System.Text;

namespace MesseLeads.Mobile.Services.Demo;

/// <summary>
/// Beantwortet alle Serveraufrufe der App mit erfundenen Daten.
/// </summary>
/// <remarks>
/// Nur im Demo-Build (<c>-p:DemoMode=true</c>) enthalten, fuer das
/// Erklaervideo. Kein Aufruf verlaesst das Geraet, es erscheinen weder echte
/// Mitarbeiter noch echte Kunden.
/// </remarks>
public sealed class DemoServerHandler : HttpMessageHandler
{
    public const string FairKey = "DEMO26";

    private static int _nextLeadId = 1000;
    private static int _nextImageId = 5000;

    private static string Today(int offsetDays) =>
        DateTime.Today.AddDays(offsetDays).ToString("yyyy-MM-dd");

    private static string Utc(TimeSpan offset) =>
        DateTime.UtcNow.Add(offset).ToString("yyyy-MM-ddTHH:mm:ssZ");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Content is not null)
        {
            // Den Inhalt immer lesen: Am Bild-Upload haengt ein FileStream.
            await request.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        // Etwas Wartezeit, damit Ladeanzeigen im Video sichtbar sind.
        await Task.Delay(350, cancellationToken);

        var path = request.RequestUri?.AbsolutePath.TrimEnd('/') ?? "";

        return path switch
        {
            "/api/mobile/auth/login" or "/api/mobile/auth/refresh" => Json(LoginJson()),
            "/api/mobile/auth/device-token" =>
                Json($"{{\"success\":true,\"deviceToken\":\"demo-device-token\",\"expiresUtc\":\"{Utc(TimeSpan.FromDays(90))}\"}}"),
            "/api/mobile/auth/device-token/revoke" or "/api/mobile/auth/logout" =>
                new HttpResponseMessage(HttpStatusCode.NoContent),
            "/api/mobile/auth/change-password" => Json("{\"success\":true}"),
            "/api/mobile/config/trade-fairs" => Json(TradeFairsJson()),
            "/api/mobile/config/lookup-groups" => Json(LookupGroupsJson()),
            "/api/mobile/config/lookups" => Json(LookupsJson()),
            // Keine Version gepflegt: im Video erscheint kein Update-Hinweis.
            "/api/mobile/app/version" => Json("{}"),
            "/api/mobile/config/required-lead-fields" => Json("[\"LastName\",\"Company\",\"Email\"]"),
            "/api/mobile/sync/lead" =>
                Json($"{{\"success\":true,\"serverId\":{Interlocked.Increment(ref _nextLeadId)}}}"),
            "/api/mobile/sync/lead-image" =>
                Json($"{{\"success\":true,\"serverImageId\":{Interlocked.Increment(ref _nextImageId)}}}"),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        };
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private static string LoginJson() =>
        $"{{\"success\":true,\"token\":\"demo-session\",\"expiresUtc\":\"{Utc(TimeSpan.FromHours(20))}\"," +
        "\"userId\":1,\"displayName\":\"Demo Benutzer\",\"isAdmin\":false,\"mustChangePassword\":false," +
        $"\"deviceTokenExpiresUtc\":\"{Utc(TimeSpan.FromDays(90))}\"}}";

    private static string TradeFairsJson() =>
        "[" +
        $"{{\"key\":\"{FairKey}\",\"label\":\"Demo-Fachmesse 2026\",\"labelEn\":\"Demo Trade Fair 2026\",\"sortOrder\":1," +
        $"\"startDate\":\"{Today(-1)}\",\"endDate\":\"{Today(2)}\",\"description\":\"Halle 3, Stand B12\",\"descriptionEn\":\"Hall 3, booth B12\"}}," +
        $"{{\"key\":\"DEMO27\",\"label\":\"Demo-Frühjahrsschau 2027\",\"labelEn\":\"Demo Spring Show 2027\",\"sortOrder\":2," +
        "\"startDate\":\"2027-03-09\",\"endDate\":\"2027-03-12\",\"description\":\"Halle 1, Stand A04\"}" +
        "]";

    private static string LookupGroupsJson() =>
        "[" +
        $"{{\"tradeFairKey\":\"{FairKey}\",\"key\":\"Interest\",\"label\":\"Interessen\",\"labelEn\":\"Interests\",\"sortOrder\":1," +
        "\"description\":\"Wofür interessiert sich der Besucher?\",\"descriptionEn\":\"What is the visitor interested in?\",\"isSingleSelection\":false,\"isRequired\":true}," +
        $"{{\"tradeFairKey\":\"{FairKey}\",\"key\":\"Potential\",\"label\":\"Potenzial\",\"labelEn\":\"Potential\",\"sortOrder\":2," +
        "\"description\":\"Wie schätzen Sie den Kontakt ein?\",\"descriptionEn\":\"How do you rate the contact?\",\"isSingleSelection\":true,\"isRequired\":false}," +
        $"{{\"tradeFairKey\":\"{FairKey}\",\"key\":\"FollowUp\",\"label\":\"Nachbearbeitung\",\"labelEn\":\"Follow-up\",\"sortOrder\":3," +
        "\"description\":\"Was soll nach der Messe passieren?\",\"descriptionEn\":\"What should happen after the fair?\",\"isSingleSelection\":false,\"isRequired\":false}" +
        "]";

    private static string LookupsJson()
    {
        var items = new List<string>
        {
            Item("Interest", "WALL", "Wandabsorber", "Wall absorbers", 1, 0, "\"options\":[\"Katalog\",\"Muster\"],\"optionsEn\":[\"Catalogue\",\"Sample\"]"),
            Item("Interest", "CEILING", "Deckensegel", "Ceiling panels", 2, 0, "\"options\":[\"Katalog\",\"Muster\"],\"optionsEn\":[\"Catalogue\",\"Sample\"]"),
            Item("Interest", "PLANNING", "Akustikplanung", "Acoustic planning", 3, 0, "\"options\":[]"),
            Item("Interest", "CHANNEL", "Infomaterial", "Information", 4, 1, "\"options\":[],\"optionA\":\"Gedruckt\",\"optionAEn\":\"Print\",\"optionB\":\"Digital\",\"optionBEn\":\"Digital\""),
            Item("Potential", "A", "A – konkretes Projekt", "A – concrete project", 1, 0, "\"options\":[]"),
            Item("Potential", "B", "B – mittelfristig", "B – medium term", 2, 0, "\"options\":[]"),
            Item("Potential", "C", "C – nur informiert", "C – just browsing", 3, 0, "\"options\":[]"),
            Item("FollowUp", "OFFER", "Angebot senden", "Send offer", 1, 0, "\"options\":[]"),
            Item("FollowUp", "VISIT", "Besuchstermin vereinbaren", "Arrange a visit", 2, 0, "\"options\":[]"),
            Item("FollowUp", "NOTE", "Notiz für den Innendienst", "Note for sales office", 3, 2, "\"options\":[]")
        };

        // Die Messen gehoeren als Gruppe "TradeFair" mit in die Tabelle.
        items.Add($"{{\"group\":\"TradeFair\",\"key\":\"{FairKey}\",\"label\":\"Demo-Fachmesse 2026\",\"sortOrder\":1," +
                  $"\"startDate\":\"{Today(-1)}\",\"endDate\":\"{Today(2)}\",\"fieldType\":0,\"isRequired\":false,\"options\":[]}}");

        return "[" + string.Join(",", items) + "]";
    }

    private static string Item(string group, string key, string label, string labelEn, int sort, int fieldType, string extra) =>
        $"{{\"tradeFairKey\":\"{FairKey}\",\"group\":\"{group}\",\"key\":\"{key}\",\"label\":\"{label}\",\"labelEn\":\"{labelEn}\"," +
        $"\"sortOrder\":{sort},\"fieldType\":{fieldType},\"isRequired\":false,{extra}}}";
}
#endif
