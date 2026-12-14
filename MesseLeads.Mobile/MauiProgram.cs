using MesseLeads.Mobile.Data;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.ViewModels;
using MesseLeads.Mobile.Views;
using Microsoft.Extensions.Logging;
using ZXing.Net.Maui.Controls;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile;

public static class MauiProgram
{
    /// <summary>
    /// Zeitgrenze fuer einen einzelnen Serveraufruf.
    /// </summary>
    /// <remarks>
    /// Der Vorgabewert von <see cref="HttpClient"/> liegt bei 100 Sekunden. Im
    /// Messe-WLAN, das haeufig gar nicht erst durchkommt, haengt die App damit
    /// pro offenem Lead anderthalb Minuten. Eine Minute reicht auch fuer ein
    /// Foto von einigen hundert Kilobyte ueber eine lahme Leitung; der
    /// Synchronisationslauf bricht ausserdem ab, sobald der erste Aufruf an der
    /// Verbindung scheitert.
    /// </remarks>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiApp<App>()
            .UseBarcodeReader()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        builder.Services.AddSingleton<SessionExpiredHandler>();

        builder.Services.AddSingleton<HttpClient>(provider =>
        {
            // Haengt sich vor jeden Aufruf und beendet die Sitzung bei HTTP 401.
            var sessionHandler = provider.GetRequiredService<SessionExpiredHandler>();

#if DEMO
            sessionHandler.InnerHandler = new Services.Demo.DemoServerHandler();

            return new HttpClient(sessionHandler)
            {
                BaseAddress = new Uri("https://demo.invalid/"),
                Timeout = RequestTimeout
            };
#elif DEBUG && ANDROID
            // Nur der Android-Emulator erreicht den lokalen Entwicklungsserver:
            // 10.0.2.2 ist dort die Loopback-Adresse des Hostrechners. Das
            // aufgeweichte Zertifikatspruefen gilt ausschliesslich hier, weil der
            // Entwicklungsserver ein selbstsigniertes Zertifikat verwendet.
            sessionHandler.InnerHandler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            return new HttpClient(sessionHandler)
            {
                BaseAddress = new Uri("https://10.0.2.2:7013/"),
                Timeout = RequestTimeout
            };
#else
            // iOS nutzt auch im Debug den regulaeren Server. Der iOS-Simulator
            // laeuft ueber Pair to Mac auf dem Mac und kann einen lokalen Server
            // auf dem Windows-Rechner ohnehin nicht erreichen. Die
            // Zertifikatspruefung bleibt dabei aktiv.
            sessionHandler.InnerHandler = new HttpClientHandler();

            return new HttpClient(sessionHandler)
            {
                BaseAddress = new Uri("https://ml.beck-heun.de:8888/"),
                Timeout = RequestTimeout
            };
#endif
        });

        builder.Services.AddSingleton<INavigationService, AppNavigationService>();
        builder.Services.AddSingleton<MobileAuthClient>();

        builder.Services.AddTransient<HomeViewModel>();
        builder.Services.AddTransient<TradeFairSelectionViewModel>();
        builder.Services.AddTransient<NewLeadStartViewModel>();
        builder.Services.AddTransient<LeadWizardViewModel>();
        builder.Services.AddTransient<DraftsViewModel>();
        builder.Services.AddTransient<HistoryViewModel>();
        builder.Services.AddTransient<SyncViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();

        builder.Services.AddSingleton<ISecureStore, MauiSecureStore>();
        builder.Services.AddSingleton<IPreferenceStore, MauiPreferenceStore>();
        builder.Services.AddSingleton<IAppPaths, MauiAppPaths>();
        builder.Services.AddSingleton<INetworkState, MauiNetworkState>();
        builder.Services.AddSingleton<IAppEnvironment, MauiAppEnvironment>();
        builder.Services.AddSingleton<LocalDatabaseService>();
        builder.Services.AddSingleton<LocalLeadService>();
        builder.Services.AddSingleton<LookupSyncService>();
        builder.Services.AddSingleton<TradeFairSelectionService>();
        builder.Services.AddSingleton<SyncHistoryService>();
        builder.Services.AddSingleton<LeadSyncService>();
        builder.Services.AddSingleton<AppUpdateService>();
        builder.Services.AddSingleton<LocalLeadImageService>();
        builder.Services.AddSingleton<ILocalAiService, LocalAiService>();
        builder.Services.AddSingleton<VCardParserService>();
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddSingleton(new LocalLlmOptions());
        builder.Services.AddSingleton<LocalLlmModelService>();
        builder.Services.AddSingleton<QwenBusinessCardPromptBuilder>();
        builder.Services.AddSingleton<QwenBusinessCardJsonParser>();
        builder.Services.AddSingleton<QwenBusinessCardService>();
        builder.Services.AddSingleton<LocalAiDiagnosticsService>();
#if DEMO
        // Fuer ein reproduzierbares Video: Kartentext ueber die Regeln statt
        // ueber das Sprachmodell auslesen, das je nach Rechner unterschiedlich
        // lange braucht.
        builder.Services.AddSingleton<ILocalLlmRuntime, UnavailableLocalLlmRuntime>();
#elif IOS
        builder.Services.AddSingleton<ILocalLlmRuntime, IosLlamaCppRuntime>();
#else
        builder.Services.AddSingleton<ILocalLlmRuntime, UnavailableLocalLlmRuntime>();
#endif

        builder.Services.AddSingleton<HeuristicBusinessCardService>();
#if IOS
        builder.Services.AddSingleton<ILocalVisionService, AppleVisionService>();
        builder.Services.AddSingleton<ICardBoundsDetector, AppleCardBoundsDetector>();
#else
        builder.Services.AddSingleton<ICardBoundsDetector, NoCardBoundsDetector>();
        builder.Services.AddSingleton<ILocalVisionService, LocalVisionService>();
#endif
#if DEMO
        // Spaeter registriert, damit diese Variante gewinnt.
        builder.Services.AddSingleton<ILocalVisionService, Services.Demo.DemoVisionService>();
#endif
#if ANDROID
        builder.Services.AddSingleton<IBarcodeImageService, ZXingBarcodeImageService>();
#elif IOS || MACCATALYST
        builder.Services.AddSingleton<IBarcodeImageService, AppleVisionBarcodeService>();
#else
        builder.Services.AddSingleton<IBarcodeImageService, UnavailableBarcodeImageService>();
#endif

#if ANDROID
        builder.Services.AddSingleton<IBiometricService, AndroidBiometricService>();
#elif IOS || MACCATALYST
        builder.Services.AddSingleton<IBiometricService, AppleBiometricService>();
#else
        builder.Services.AddSingleton<IBiometricService, UnavailableBiometricService>();
#endif
#if IOS
        builder.Services.AddSingleton<IBiometricVault, AppleBiometricVault>();
#else
        builder.Services.AddSingleton<IBiometricVault, UnavailableBiometricVault>();
#endif

        builder.Services.AddSingleton<AuthSessionService>();
        builder.Services.AddSingleton<OfflineLoginService>();
        builder.Services.AddSingleton<DeviceTokenStore>();
        builder.Services.AddSingleton<AppLoginService>();
        builder.Services.AddSingleton<AutoSyncService>();
        builder.Services.AddSingleton<AppStartupService>();
        builder.Services.AddSingleton<UserActivityTracker>();
        builder.Services.AddSingleton<SharedDeviceService>();
        builder.Services.AddSingleton<SharedDeviceUploadService>();

        builder.Services.AddTransient<ChangePasswordViewModel>();
        builder.Services.AddTransient<ChangePasswordPage>();
        builder.Services.AddTransient<DevicePinPage>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<TradeFairSelectionPage>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<NewLeadStartPage>();
        builder.Services.AddTransient<LeadWizardPage>();
        builder.Services.AddTransient<DraftsPage>();
        builder.Services.AddTransient<HistoryPage>();
        builder.Services.AddTransient<SyncPage>();
        builder.Services.AddTransient<SettingsPage>();

#if IOS
        Microsoft.Maui.Handlers.WindowHandler.Mapper.AppendToMapping("UserActivity", (handler, _) =>
        {
            if (!handler.PlatformView.GestureRecognizers?.OfType<Platforms.iOS.ActivityGestureRecognizer>().Any() ?? true)
            {
                handler.PlatformView.AddGestureRecognizer(new Platforms.iOS.ActivityGestureRecognizer());
            }
        });
#endif

        return builder.Build();
    }
}
