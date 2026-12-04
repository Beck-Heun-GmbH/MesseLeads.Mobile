using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Controls;

public partial class AppHeaderView : ContentView
{
    public static readonly BindableProperty GreetingProperty =
        BindableProperty.Create(nameof(Greeting), typeof(string), typeof(AppHeaderView), "FoxyLeads");

    public static readonly BindableProperty SubtitleProperty =
        BindableProperty.Create(nameof(Subtitle), typeof(string), typeof(AppHeaderView), "FoxyLeads");

    public static readonly BindableProperty ShowBackButtonProperty =
        BindableProperty.Create(nameof(ShowBackButton), typeof(bool), typeof(AppHeaderView), false);

    public static readonly BindableProperty ShowMenuButtonProperty =
        BindableProperty.Create(nameof(ShowMenuButton), typeof(bool), typeof(AppHeaderView), true);

    public static readonly BindableProperty HomeEnabledProperty =
        BindableProperty.Create(nameof(HomeEnabled), typeof(bool), typeof(AppHeaderView), true);

    /// <summary>
    /// Zeigt den Sprachumschalter in der Kopfzeile. Absichtlich nicht auf
    /// jeder Seite: waehrend der Erfassung wuerde ein Wechsel mitten im
    /// Wizard die bereits aufgebauten Schritte nicht mehr erreichen.
    /// </summary>
    public static readonly BindableProperty ShowLanguageSwitchProperty =
        BindableProperty.Create(nameof(ShowLanguageSwitch), typeof(bool), typeof(AppHeaderView), false);

    public static readonly BindableProperty MenuCommandProperty =
        BindableProperty.Create(nameof(MenuCommand), typeof(Command), typeof(AppHeaderView));

    public string Greeting
    {
        get => (string)GetValue(GreetingProperty);
        set => SetValue(GreetingProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public bool ShowBackButton
    {
        get => (bool)GetValue(ShowBackButtonProperty);
        set => SetValue(ShowBackButtonProperty, value);
    }

    public bool ShowMenuButton
    {
        get => (bool)GetValue(ShowMenuButtonProperty);
        set => SetValue(ShowMenuButtonProperty, value);
    }

    public bool HomeEnabled
    {
        get => (bool)GetValue(HomeEnabledProperty);
        set => SetValue(HomeEnabledProperty, value);
    }

    public bool ShowLanguageSwitch
    {
        get => (bool)GetValue(ShowLanguageSwitchProperty);
        set => SetValue(ShowLanguageSwitchProperty, value);
    }

    public Command? MenuCommand
    {
        get => (Command?)GetValue(MenuCommandProperty);
        set => SetValue(MenuCommandProperty, value);
    }

    public AppHeaderView()
    {
        InitializeComponent();
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("..");
    }

    private async void OnHomeTapped(object? sender, TappedEventArgs e)
    {
        if (!HomeEnabled)
        {
            return;
        }

        await Shell.Current.GoToAsync("//home");
    }

    private async void OnMenuTapped(object? sender, TappedEventArgs e)
    {
        var texts = LocalizationService.Current;

        var drafts = texts.Get("Menu_Drafts");
        var history = texts.Get("Menu_History");
        var sync = texts.Get("Menu_Sync");
        var settings = texts.Get("Menu_Settings");
        var home = texts.Get("Menu_Home");

        var action = await Shell.Current.DisplayActionSheetAsync(
            texts.Get("App_Name"),
            texts.Get("Common_Cancel"),
            null,
            drafts,
            history,
            sync,
            settings,
            home);

        if (action == drafts)
        {
            await Shell.Current.GoToAsync("drafts");
        }
        else if (action == history)
        {
            await Shell.Current.GoToAsync("history");
        }
        else if (action == sync)
        {
            await Shell.Current.GoToAsync("sync");
        }
        else if (action == settings)
        {
            await Shell.Current.GoToAsync("settings");
        }
        else if (action == home)
        {
            await Shell.Current.GoToAsync("//home");
        }
    }
}
