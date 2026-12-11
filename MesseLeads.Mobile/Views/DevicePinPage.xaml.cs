using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.Views;

public partial class DevicePinPage : ContentPage
{
    private readonly AppLoginService _loginService;
    private readonly AppStartupService _startupService;
    private readonly INavigationService _navigationService;

    public DevicePinPage(
        AppLoginService loginService,
        AppStartupService startupService,
        INavigationService navigationService)
    {
        InitializeComponent();
        _loginService = loginService;
        _startupService = startupService;
        _navigationService = navigationService;
    }

    private static LocalizationService Texts => LocalizationService.Current;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        PinEntry.Text = "";
        RepeatEntry.Text = "";
        ErrorLabel.IsVisible = false;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;
        var pin = PinEntry.Text ?? "";

        if (pin != (RepeatEntry.Text ?? ""))
        {
            ShowError(Texts.Get("Pin_Mismatch"));
            return;
        }

        try
        {
            SaveButton.IsEnabled = false;

            var problem = await _loginService.SetDevicePinAsync(pin);
            if (problem != DevicePinProblem.None)
            {
                ShowError(Texts.Get(problem switch
                {
                    DevicePinProblem.NotDigits => "Pin_ProblemDigits",
                    DevicePinProblem.TooSimple => "Pin_ProblemSimple",
                    _ => "Pin_ProblemLength"
                }));
                return;
            }

            PinEntry.Text = "";
            RepeatEntry.Text = "";
            await _startupService.StartAsync();
        }
        catch (Exception ex)
        {
            ShowError(Texts.Format("Login_FailedFormat", ex.Message));
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private async void OnSignOutClicked(object? sender, EventArgs e)
    {
        await _loginService.SignOutAsync(keepPasswordlessSignIn: true);
        await _navigationService.GoToLoginAsync();
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
