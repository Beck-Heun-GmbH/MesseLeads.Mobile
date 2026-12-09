using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.Views;

public partial class LoginPage : ContentPage
{
    private readonly AppLoginService _loginService;
    private readonly AppStartupService _startupService;

    public LoginPage(
        AppLoginService loginService,
        AppStartupService startupService)
    {
        InitializeComponent();
        VersionLabel.Text = LocalizationService.Current.Format(
            "Login_VersionFormat", AppInfo.VersionString, AppInfo.BuildString);
        _loginService = loginService;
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

        _ = PrepareBiometricLoginAsync();
    }

    /// <summary>
    /// Zeigt den Knopf fuer die Anmeldung ohne Passwort, wenn dieses Geraet
    /// dafuer eingerichtet ist.
    /// </summary>
    /// <remarks>
    /// Die Abfrage startet bewusst nicht von allein: Auf einem Standgeraet
    /// wechseln sich mehrere Benutzer ab, und wer sich als jemand anderes
    /// anmelden will, soll nicht erst einen Dialog wegwischen muessen.
    /// </remarks>
    private async Task PrepareBiometricLoginAsync()
    {
        try
        {
            if (!await _loginService.IsBiometricSignInReadyAsync())
            {
                BiometricButton.IsVisible = false;
                return;
            }

            var method = await _loginService.GetBiometricMethodAsync();

            BiometricButton.Text = LocalizationService.Current.Format(
                "Biometric_SignInFormat",
                LocalizationService.Current.Get(method switch
                {
                    BiometricMethod.Face => "Biometric_MethodFace",
                    BiometricMethod.Fingerprint => "Biometric_MethodFingerprint",
                    _ => "Biometric_MethodGeneric"
                }));

            BiometricButton.IsVisible = true;

            if (string.IsNullOrWhiteSpace(UsernameEntry.Text) &&
                await _loginService.GetBiometricUserNameAsync() is { Length: > 0 } userName)
            {
                UsernameEntry.Text = userName;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Biometrie-Knopf konnte nicht vorbereitet werden: " + ex);
            BiometricButton.IsVisible = false;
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

            var attempt = await _loginService.SignInAsync(username, password);

            if (!attempt.IsUnlocked)
            {
                ShowError(attempt.Message ?? LocalizationService.Current.Get("Login_Failed"));
                return;
            }

            PasswordEntry.Text = string.Empty;
            await ContinueAsync(attempt);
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

    private async void OnBiometricLoginClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;

        try
        {
            SetLoading(true);

            var attempt = await _loginService.SignInWithBiometricsAsync();

            if (attempt.IsUnlocked)
            {
                await ContinueAsync(attempt);
                return;
            }

            // Ein abgebrochener Fingerabdruck braucht keine Fehlermeldung;
            // der Benutzer hat ihn gerade selbst weggedrueckt.
            if (attempt.Outcome == LoginOutcome.BiometricFailed)
            {
                return;
            }

            ShowError(attempt.Message ?? LocalizationService.Current.Get("Login_Failed"));

            // Wurde das Geraete-Token dabei entwertet, verschwindet der Knopf.
            await PrepareBiometricLoginAsync();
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

    /// <summary>
    /// Gemeinsamer Abschluss beider Wege.
    /// </summary>
    /// <remarks>
    /// Nach einer Anmeldung ohne Verbindung steht ein Hinweis, denn der
    /// Abgleich bleibt dann liegen - das soll niemand erst auf der Sync-Seite
    /// merken.
    /// </remarks>
    private async Task ContinueAsync(LoginAttempt attempt)
    {
        if (attempt.Outcome == LoginOutcome.OfflineUnlocked)
        {
            await DisplayAlertAsync(
                LocalizationService.Current.Get("Login_OfflineTitle"),
                attempt.Message ?? LocalizationService.Current.Get("Login_OfflineUnlocked"),
                "OK");
        }

        await _startupService.StartAsync();
    }

    private async void OnPrivacyPolicyClicked(object? sender, EventArgs e)
    {
        await PrivacyPolicyLauncher.OpenAsync(this);
    }

    private void SetLoading(bool isLoading)
    {
        LoginButton.IsEnabled = !isLoading;
        BiometricButton.IsEnabled = !isLoading;
        LoadingIndicator.IsVisible = isLoading;
        LoadingIndicator.IsRunning = isLoading;
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
