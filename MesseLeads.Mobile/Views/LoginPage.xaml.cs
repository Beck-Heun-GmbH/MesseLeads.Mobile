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
        VersionLabel.Text = $"Version {AppInfo.VersionString} ({AppInfo.BuildString})";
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
            ShowError("Die Anmeldung ist abgelaufen. Bitte melde dich erneut an.");
        }
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;

        var username = UsernameEntry.Text?.Trim() ?? "";
        var password = PasswordEntry.Text ?? "";

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Bitte Benutzername und Passwort eingeben.");
            return;
        }

        try
        {
            SetLoading(true);

            var result = await _authClient.LoginAsync(username, password);

            if (!result.Success || string.IsNullOrWhiteSpace(result.Token))
            {
                ShowError(result.Error ?? "Login fehlgeschlagen.");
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
            ShowError("Login konnte nicht ausgeführt werden: " + ex.Message);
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
