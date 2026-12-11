using System.Diagnostics;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.ViewModels;

namespace MesseLeads.Mobile.Views;

public partial class HomePage : ContentPage
{
    private readonly HomeViewModel _viewModel;

    public HomePage(HomeViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        LocalizationService.Current.LanguageChanged += OnLanguageChanged;
        _viewModel.Attach();

        try
        {
            await _viewModel.LoadAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("HomePage konnte nicht geladen werden: " + ex);
            await Shell.Current.DisplayAlertAsync(
                LocalizationService.Current.Get("Home_StartProblemTitle"),
                LocalizationService.Current.Get("Home_StartProblemText"),
                "OK");
            await Shell.Current.GoToAsync("//login");
        }
    }

    protected override void OnDisappearing()
    {
        LocalizationService.Current.LanguageChanged -= OnLanguageChanged;
        _viewModel.Detach();
        base.OnDisappearing();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _viewModel.ApplyLanguage();
    }
}
