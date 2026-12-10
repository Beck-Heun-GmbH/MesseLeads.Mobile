using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

public partial class ChangePasswordViewModel : BaseViewModel
{
    private readonly MobileAuthClient _authClient;
    private readonly AuthSessionService _sessionService;
    private readonly AppLoginService _loginService;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private string newPassword = string.Empty;

    [ObservableProperty]
    private string confirmPassword = string.Empty;

    [ObservableProperty]
    private string errorText = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);

    public ChangePasswordViewModel(
        MobileAuthClient authClient,
        AuthSessionService sessionService,
        AppLoginService loginService,
        INavigationService navigationService)
    {
        _authClient = authClient;
        _sessionService = sessionService;
        _loginService = loginService;
        _navigationService = navigationService;

        Title = Texts.Get("Password_Title");
    }

    partial void OnErrorTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ErrorText = string.Empty;

        // Nicht kuerzen: Die Anmeldung nimmt das Passwort so, wie es getippt
        // wird. Vorher wurden Leerzeichen am Rand hier still entfernt, beim
        // Anmelden aber nicht - wer eines mitgetippt hatte, kam danach mit
        // genau derselben Eingabe nicht mehr hinein.
        var password = NewPassword ?? string.Empty;
        var confirmation = ConfirmPassword ?? string.Empty;

        if (string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(confirmation))
        {
            ErrorText = Texts.Get("Password_BothFieldsRequired");
            return;
        }

        if (password != password.Trim())
        {
            ErrorText = Texts.Get("Password_EdgeWhitespace");
            return;
        }

        if (password.Length < 8)
        {
            ErrorText = Texts.Get("Password_TooShort");
            return;
        }

        if (!string.Equals(
                password,
                confirmation,
                StringComparison.Ordinal))
        {
            ErrorText = Texts.Get("Password_Mismatch");
            return;
        }

        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;

            var result = await _authClient.ChangePasswordAsync(password);

            if (!result.Success)
            {
                ErrorText = result.Error ?? Texts.Get("Password_ChangeFailed");

                return;
            }

            // Der Offline-Nachweis haengt am alten Passwort, die Geraete-Token
            // hat der Server beim Wechsel bereits zurueckgezogen. Beides muss
            // weg, sonst liesse sich mit dem alten Passwort weiterarbeiten.
            _loginService.ForgetPasswordlessSignIn();
            _sessionService.EndSession();

            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;

            await Shell.Current.DisplayAlertAsync(
                Texts.Get("Password_SavedTitle"),
                Texts.Get("Password_SavedText"),
                "OK");

            await _navigationService.GoToLoginAsync();
        }
        catch (Exception ex)
        {
            ErrorText = Texts.Format("Password_ChangeFailedFormat", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
