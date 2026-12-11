using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.ViewModels;

namespace MesseLeads.Mobile.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _viewModel = viewModel;
    }

    private async void OnPrivacyRowTapped(object? sender, TappedEventArgs e)
    {
        await MesseLeads.Mobile.Services.PrivacyPolicyLauncher.OpenAsync(this);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Nur solange die Seite sichtbar ist: der Lokalisierungsdienst lebt so
        // lange wie die App und wuerde die Seite sonst am Leben halten.
        LocalizationService.Current.LanguageChanged += OnLanguageChanged;

        await _viewModel.LoadAsync();
    }

    protected override void OnDisappearing()
    {
        LocalizationService.Current.LanguageChanged -= OnLanguageChanged;
        base.OnDisappearing();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _viewModel.ApplyLanguage();
    }
}
