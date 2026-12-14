using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.Tests.Fakes;

/// <summary>
/// Die echten Dienste fuer Sync und Anmeldung, verdrahtet wie in
/// MauiProgram - nur mit Attrappen statt Geraet und Server. Die Datenbank
/// ist eine echte SQLite-Datei in einem eigenen Temp-Verzeichnis.
/// </summary>
public sealed class ServiceTestBed : IDisposable
{
    public const string Token = "sitzungs-token";
    public const int UserId = 7;

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), $"messeleads-tests-{Guid.NewGuid():N}");

    public ServiceTestBed()
    {
        Directory.CreateDirectory(_directory);

        var client = new HttpClient(Server) { BaseAddress = new Uri("https://server.test/") };
        var paths = new FakeAppPaths(_directory);

        Database = new LocalDatabaseService(paths);
        Session = new AuthSessionService(SecureStore);
        TradeFairs = new TradeFairSelectionService(client, Database, SecureStore);
        Lookups = new LookupSyncService(client, Database, SecureStore, Preferences);
        Leads = new LocalLeadService(Database, TradeFairs, Session);
        Images = new LocalLeadImageService(Database, paths);
        History = new SyncHistoryService(Database, Session);
        Updates = new AppUpdateService(client, Preferences, Environment);
        Sync = new LeadSyncService(client, Leads, Images, History, TradeFairs, Session, Lookups, SecureStore, Network, Updates);

        AuthClient = new MobileAuthClient(client, Session, SecureStore, Environment);
        OfflineLogins = new OfflineLoginService(SecureStore);
        Vault = new FakeBiometricVault(Biometrics);
        DeviceTokens = new DeviceTokenStore(SecureStore, Vault);
        SharedDevice = new SharedDeviceService(SecureStore, Session, OfflineLogins);
        Login = new AppLoginService(AuthClient, Session, OfflineLogins, DeviceTokens, Biometrics, SharedDevice);
        SharedUploads = new SharedDeviceUploadService(SharedDevice, Leads, Sync, AuthClient, Session, Network);

        // Ohne eigene Pflichtfelder: Der Server verlangt nichts zusaetzlich.
        Server.On("api/mobile/config/required-lead-fields", () => FakeServer.Json("[]"));
    }

    public FakeServer Server { get; } = new();
    public FakeSecureStore SecureStore { get; } = new();
    public FakePreferenceStore Preferences { get; } = new();
    public FakeNetworkState Network { get; } = new();
    public FakeBiometricService Biometrics { get; } = new();
    public FakeAppEnvironment Environment { get; } = new();
    public AppUpdateService Updates { get; }

    public FakeBiometricVault Vault { get; }

    public LocalDatabaseService Database { get; }
    public AuthSessionService Session { get; }
    public TradeFairSelectionService TradeFairs { get; }
    public LookupSyncService Lookups { get; }
    public LocalLeadService Leads { get; }
    public LocalLeadImageService Images { get; }
    public SyncHistoryService History { get; }
    public LeadSyncService Sync { get; }
    public MobileAuthClient AuthClient { get; }
    public OfflineLoginService OfflineLogins { get; }
    public DeviceTokenStore DeviceTokens { get; }
    public AppLoginService Login { get; }
    public SharedDeviceService SharedDevice { get; }
    public SharedDeviceUploadService SharedUploads { get; }

    /// <summary>Angemeldet wie nach einem erfolgreichen Login.</summary>
    public Task SignInAsync() => Session.SaveLoginAsync(
        new MobileLoginResponse { Success = true, Token = Token, UserId = UserId, DisplayName = "Benutzer" },
        "benutzer");

    /// <summary>Ein abgeschlossener Lead, der auf den Upload wartet.</summary>
    public async Task<LocalLead> AddPendingLeadAsync(string lastName = "Nachname")
    {
        var lead = await Leads.CreateDraftAsync();
        lead.FirstName = "Vorname";
        lead.LastName = lastName;
        lead.Company = "Beispiel GmbH";
        lead.Email = "kontakt@example.com";
        lead.SyncStatus = "PendingUpload";
        await Leads.SaveAsync(lead);
        return lead;
    }

    public async Task<LocalLead> ReloadAsync(LocalLead lead) =>
        await Leads.GetAsync(lead.LocalId) ?? throw new InvalidOperationException("Lead fehlt.");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // SQLite haelt die Datei bis zum Prozessende offen; das Temp-
            // Verzeichnis raeumt das System auf.
        }
    }
}
