#if DEMO
using System.Diagnostics;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.ViewModels;
using MesseLeads.Mobile.Views;

namespace MesseLeads.Mobile.Services.Demo;

/// <summary>
/// Fuehrt die App fuer das Erklaervideo selbsttaetig vor.
/// </summary>
/// <remarks>
/// Jede Szene dauert so lange wie ihr Sprechertext (<see cref="DemoTimings"/>).
/// Die Szenen beginnen zu festen Zeitpunkten ab dem Ende des schwarzen
/// Startbilds, damit sich die Tonspur spaeter genau anlegen laesst. Alle
/// Daten sind erfunden.
/// </remarks>
internal static class DemoTour
{
    private const string QrVCard =
        "BEGIN:VCARD\nVERSION:3.0\nN:Beispiel;Jonas;;;\nFN:Jonas Beispiel\nORG:Werkhalle Süd AG\n" +
        "TITLE:Facility Manager\nTEL;TYPE=WORK:+49 89 555 0142\nADR;TYPE=WORK:;;Lindenweg 7;München;;80331;Deutschland\nEND:VCARD";

    private static readonly Stopwatch Clock = new();
    private static double _sceneStart;
    private static double _sceneLength;

    private static INavigationService Navigation => App.Services.GetRequiredService<INavigationService>();

    public static async Task RunAsync()
    {
        try
        {
            await WaitForAsync(() => Shell.Current?.CurrentPage is LoginPage, 120);
            LocalizationService.Current.Set(AppLanguage.German);
            DemoFrameTicker.Start();
            await Task.Delay(1500);

            // Schwarzes Startbild als Schnittmarke fuer die Tonspur.
            var marker = new ContentPage { BackgroundColor = Colors.Black };
            await Shell.Current.Navigation.PushModalAsync(marker, false);
            await Task.Delay(3000);
            await Shell.Current.Navigation.PopModalAsync(false);
            Clock.Start();

            double start = 0;
            foreach (var (id, seconds) in DemoTimings.Scenes)
            {
                _sceneStart = start;
                _sceneLength = seconds;
                await UntilAsync(start);
                Log($"DEMO Szene {id} bei {Clock.Elapsed.TotalSeconds:F1}s (Soll {start:F1}s)");

                try
                {
                    await RunSceneAsync(id);
                }
                catch (Exception ex)
                {
                    Log($"DEMO Szene {id} fehlgeschlagen: {ex}");
                }

                start += seconds;
            }
        }
        catch (Exception ex)
        {
            Log("DEMO Tour abgebrochen: " + ex);
        }
    }

    private static async Task RunSceneAsync(string id)
    {
        switch (id)
        {
            case "intro":
                break;

            case "sprache":
                await AtAsync(0.25);
                LocalizationService.Current.Set(AppLanguage.English);
                await AtAsync(0.75);
                LocalizationService.Current.Set(AppLanguage.German);
                break;

            case "login":
            {
                var page = (LoginPage)Shell.Current.CurrentPage;
                await AtAsync(0.1);
                await TypeAsync(page.FindByName<Entry>("UsernameEntry"), "demo.stand");
                await AtAsync(0.3);
                await TypeAsync(page.FindByName<Entry>("PasswordEntry"), "Demo-2026!");
                await AtAsync(0.88);
                page.FindByName<Button>("LoginButton").SendClicked();
                break;
            }

            case "messe":
            {
                var vm = await ViewModelAsync<TradeFairSelectionViewModel>();
                await WaitForAsync(() => vm.TradeFairs.Count > 0, 10);
                await AtAsync(0.45);
                vm.SelectedTradeFair = vm.TradeFairs[0];
                await AtAsync(0.85);
                await vm.ConfirmCommand.ExecuteAsync(null);
                break;
            }

            case "start":
                await ViewModelAsync<HomeViewModel>();
                break;

            case "neuerlead":
            {
                var home = await ViewModelAsync<HomeViewModel>();
                await AtAsync(0.1);
                await home.NewLeadCommand.ExecuteAsync(null);
                break;
            }

            case "foto":
            {
                var start = await ViewModelAsync<NewLeadStartViewModel>();
                await AtAsync(0.05);
                await start.StartWithPhotoCommand.ExecuteAsync(null);
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                try
                {
                    await WaitForAsync(() => wizard.CurrentStepKind == LeadWizardStepKind.CropImage, 15);
                }
                finally
                {
                    Log($"DEMO Foto: Schritt={wizard.CurrentStepKind}, Bild={wizard.ImageStatusText}, KI={wizard.AiStatusText}");
                }
                break;
            }

            case "analyse":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.1);
                _ = wizard.CropBusinessCardImageCommand.ExecuteAsync(null);
                break;
            }

            case "kontakt":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await WaitForAsync(() => wizard.CurrentStepKind == LeadWizardStepKind.Contact, 20);
                await AtAsync(0.5);
                if (string.IsNullOrWhiteSpace(wizard.Salutation))
                {
                    wizard.SelectSalutationCommand.Execute(wizard.SalutationFemale);
                }
                break;
            }

            case "adresse":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.05);
                await wizard.NextCommand.ExecuteAsync(null);
                break;
            }

            case "interessen":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.05);
                await wizard.NextCommand.ExecuteAsync(null);
                await AtAsync(0.4);
                await SelectOptionAsync(wizard, "WALL", "Muster");
                await AtAsync(0.55);
                await SelectOptionAsync(wizard, "CEILING", "Katalog");
                await AtAsync(0.85);
                if (Item(wizard, "CHANNEL") is { } channel)
                {
                    await wizard.ChooseOptionBCommand.ExecuteAsync(channel);
                }
                break;
            }

            case "potenzial":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.05);
                await wizard.NextCommand.ExecuteAsync(null);
                await AtAsync(0.55);
                if (Item(wizard, "A") is { } a)
                {
                    await wizard.ToggleSelectionCommand.ExecuteAsync(a);
                }
                break;
            }

            case "nachbearbeitung":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.05);
                await wizard.NextCommand.ExecuteAsync(null);
                await AtAsync(0.25);
                if (Item(wizard, "VISIT") is { } visit)
                {
                    await wizard.ToggleSelectionCommand.ExecuteAsync(visit);
                }
                await AtAsync(0.45);
                wizard.FollowUpDate = NextWorkday(DateTime.Today.AddDays(10));
                await AtAsync(0.52);
                wizard.FollowUpTime = new TimeSpan(10, 0, 0);
                await AtAsync(0.62);
                if (Item(wizard, "NOTE") is { } note)
                {
                    await TypeAsync(text => note.TextValue = text, "Angebot für zwei Besprechungsräume vorbereiten.");
                    await wizard.SaveTextCommand.ExecuteAsync(null);
                }
                break;
            }

            case "zusammenfassung":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.05);
                await wizard.NextCommand.ExecuteAsync(null);
                break;
            }

            case "fertig":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.12);
                await wizard.FinishCommand.ExecuteAsync(null);
                break;
            }

            case "qr":
            {
                await Shell.Current.GoToAsync("//home");
                var home = await ViewModelAsync<HomeViewModel>();
                await home.NewLeadCommand.ExecuteAsync(null);
                var start = await ViewModelAsync<NewLeadStartViewModel>();
                await AtAsync(0.2);
                await start.StartWithQrCommand.ExecuteAsync(null);
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await WaitForAsync(() => wizard.CurrentStepKind == LeadWizardStepKind.QrScan, 10);
                await AtAsync(0.5);
                await wizard.AcceptQrCodeAsync(QrVCard);
                break;
            }

            case "pflicht":
            {
                var wizard = await ViewModelAsync<LeadWizardViewModel>();
                await AtAsync(0.05);
                await wizard.NextCommand.ExecuteAsync(null);
                await AtAsync(0.2);
                // Die E-Mail fehlt im QR-Code und ist am Demo-Server Pflicht.
                await wizard.NextCommand.ExecuteAsync(null);
                await AtAsync(0.65);
                await TypeAsync(text => wizard.Email = text, "j.beispiel@werkhalle-sued.example");
                break;
            }

            case "entwurf":
                await Shell.Current.GoToAsync("//home");
                await ViewModelAsync<HomeViewModel>();
                await Navigation.GoToDraftsAsync();
                break;

            case "verlauf":
                await Shell.Current.GoToAsync("//home");
                await ViewModelAsync<HomeViewModel>();
                await Navigation.GoToHistoryAsync();
                break;

            case "sync":
            {
                await Shell.Current.GoToAsync("//home");
                await ViewModelAsync<HomeViewModel>();
                await Navigation.GoToSyncAsync();
                var vm = await ViewModelAsync<SyncViewModel>();
                await AtAsync(0.45);
                await vm.SyncCommand.ExecuteAsync(null);
                break;
            }

            case "einstellungen":
                await Shell.Current.GoToAsync("//home");
                await ViewModelAsync<HomeViewModel>();
                await Navigation.GoToSettingsAsync();
                break;

            case "ende":
                await AtAsync(0.15);
                await Shell.Current.GoToAsync("//home");
                break;
        }
    }

    public static void Log(string text) => Console.WriteLine(text);

    private static SelectableLookupItem? Item(LeadWizardViewModel wizard, string key) =>
        wizard.CurrentLookupItems.FirstOrDefault(x => x.Key == key);

    private static async Task SelectOptionAsync(LeadWizardViewModel wizard, string key, string option)
    {
        if (Item(wizard, key)?.Options.FirstOrDefault(o => o.Value == option) is { } match)
        {
            await wizard.ToggleOptionCommand.ExecuteAsync(match);
        }
    }

    private static DateTime NextWorkday(DateTime date)
    {
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            date = date.AddDays(1);
        }

        return date;
    }

    /// <summary>Wartet bis zu einem Anteil der laufenden Szene.</summary>
    private static Task AtAsync(double fraction) => UntilAsync(_sceneStart + fraction * _sceneLength);

    private static async Task UntilAsync(double seconds)
    {
        var remaining = seconds - Clock.Elapsed.TotalSeconds;

        if (remaining > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(remaining));
        }
    }

    private static Task TypeAsync(Entry entry, string text) => TypeAsync(t => entry.Text = t, text);

    private static async Task TypeAsync(Action<string> set, string text)
    {
        for (var i = 1; i <= text.Length; i++)
        {
            set(text[..i]);
            await Task.Delay(55);
        }
    }

    private static async Task<T> ViewModelAsync<T>() where T : class
    {
        T? vm = null;
        await WaitForAsync(() => (vm = Shell.Current?.CurrentPage?.BindingContext as T) is not null, 15);
        return vm ?? throw new InvalidOperationException($"{typeof(T).Name} nicht erreicht.");
    }

    private static async Task WaitForAsync(Func<bool> condition, double timeoutSeconds)
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.Elapsed.TotalSeconds > timeoutSeconds)
            {
                throw new TimeoutException("Demo: Zustand nicht erreicht.");
            }

            await Task.Delay(100);
        }
    }
}
#endif
