using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.Views;

public partial class LoginPage : ContentPage
{
    private readonly MobileAuthClient _authClient;
    private readonly AuthSessionService _sessionService;
    private readonly INavigationService _navigationService;
    private readonly AppStartupService _startupService;

    public LoginPage(
        MobileAuthClient authClient,
        AuthSessionService sessionService,
        INavigationService navigationService,
        AppStartupService startupService)
    {
        InitializeComponent();
        VersionLabel.Text = LocalizationService.Current.Format(
            "Login_VersionFormat", AppInfo.VersionString, AppInfo.BuildString);
        _authClient = authClient;
        _sessionService = sessionService;
        _navigationService = navigationService;
        _startupService = startupService;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Wurde die Sitzung unterwegs vom Server abgelehnt, soll hier der Grund
        // stehen und nicht nur eine kommentarlos zurueckgesetzte Anmeldemaske.
        if (SessionExpiredNotice.Consume())
        {
            ShowError(LocalizationService.Current.Get("Common_SessionExpired"));
        }
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;

        var username = UsernameEntry.Text?.Trim() ?? "";
        var password = PasswordEntry.Text ?? "";

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            ShowError(LocalizationService.Current.Get("Login_MissingCredentials"));
            return;
        }

        try
        {
            SetLoading(true);

            var result = await _authClient.LoginAsync(username, password);

            if (!result.Success || string.IsNullOrWhiteSpace(result.Token))
            {
                ShowError(result.Error ?? LocalizationService.Current.Get("Login_Failed"));
                return;
            }

            await _sessionService.SaveLoginAsync(result, username);

            if (result.MustChangePassword)
            {
                await _navigationService.GoToChangePasswordAsync();
                return;
            }

            await _startupService.ContinueAfterAuthenticationAsync();
        }
        catch (Exception ex)
        {
            ShowError(LocalizationService.Current.Format("Login_FailedFormat", ex.Message));
        }
        finally
        {
            SetLoading(false);
        }
    }

    private async void OnPrivacyPolicyClicked(object? sender, EventArgs e)
    {
        await PrivacyPolicyLauncher.OpenAsync(this);
    }

    private void SetLoading(bool isLoading)
    {
        LoginButton.IsEnabled = !isLoading;
        LoadingIndicator.IsVisible = isLoading;
        LoadingIndicator.IsRunning = isLoading;
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
