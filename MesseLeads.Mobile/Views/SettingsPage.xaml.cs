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

    private async void OnPrivacyPolicyClicked(object? sender, EventArgs e)
    {
        await MesseLeads.Mobile.Services.PrivacyPolicyLauncher.OpenAsync(this);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
