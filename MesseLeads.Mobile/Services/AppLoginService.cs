using System.Diagnostics;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Wie eine Anmeldung ausgegangen ist.
/// </summary>
public enum LoginOutcome
{
    /// <summary>Sitzung am Server steht.</summary>
    Success,

    /// <summary>Lokal entsperrt, ohne Sitzung am Server.</summary>
    OfflineUnlocked,

    /// <summary>Der Server hat die Anmeldung abgelehnt.</summary>
    Rejected,

    /// <summary>Kein Netz und die Offline-Frist ist abgelaufen.</summary>
    OfflineExpired,

    /// <summary>Kein Netz und auf diesem Geraet liegt kein Nachweis.</summary>
    OfflineUnavailable,

    /// <summary>Biometrie nicht verfuegbar oder nicht eingerichtet.</summary>
    BiometricUnavailable,

    /// <summary>Die Pruefung wurde abgebrochen oder schlug fehl.</summary>
    BiometricFailed,

    /// <summary>Fuer dieses Geraet ist keine Anmeldung ohne Passwort eingerichtet.</summary>
    NotConfigured,

    /// <summary>Unerwarteter Fehler.</summary>
    Failed
}

/// <summary>Ergebnis samt Text fuer die Oberflaeche.</summary>
public sealed record LoginAttempt(LoginOutcome Outcome, string? Message = null)
{
    /// <summary>Die App darf aufgehen.</summary>
    public bool IsUnlocked =>
        Outcome is LoginOutcome.Success or LoginOutcome.OfflineUnlocked;
}

/// <summary>
/// Fuehrt die drei Wege in die App zusammen: Passwort, Biometrie und
/// Anmeldung ohne Verbindung.
/// </summary>
/// <remarks>
/// Die Regeln dahinter stehen bewusst an einer Stelle und nicht in der
/// Loginseite, weil auch die Einstellungen sie brauchen - und weil sich
/// sonst kaum nachlesen laesst, wann die App ohne Serverkontakt aufgeht.
///
/// Grundsatz: Ohne Verbindung wird nur entsperrt, was vorher mit Verbindung
/// bestaetigt wurde. Das Geraete-Token holt eine echte Sitzung, der
/// Offline-Nachweis oeffnet nur die lokalen Daten.
/// </remarks>
public sealed class AppLoginService
{
    private readonly MobileAuthClient _authClient;
    private readonly AuthSessionService _sessionService;
    private readonly OfflineLoginService _offlineLoginService;
    private readonly DeviceTokenStore _deviceTokenStore;
    private readonly IBiometricService _biometricService;
    private readonly SharedDeviceService _sharedDevice;

    public AppLoginService(
        MobileAuthClient authClient,
        AuthSessionService sessionService,
        OfflineLoginService offlineLoginService,
        DeviceTokenStore deviceTokenStore,
        IBiometricService biometricService,
        SharedDeviceService sharedDevice)
    {
        _sharedDevice = sharedDevice;
        _authClient = authClient;
        _sessionService = sessionService;
        _offlineLoginService = offlineLoginService;
        _deviceTokenStore = deviceTokenStore;
        _biometricService = biometricService;
    }

    private static LocalizationService Texts => LocalizationService.Current;

    /// <summary>
    /// Anmeldung mit Benutzername und Passwort, mit Rueckfall auf die
    /// Offline-Anmeldung, wenn der Server nicht erreichbar ist.
    /// </summary>
    public async Task<LoginAttempt> SignInAsync(
        string userName,
        string password,
        CancellationToken cancellationToken = default)
    {
        var response = await _authClient.LoginAsync(userName, password, cancellationToken);

        if (response.Success && !string.IsNullOrWhiteSpace(response.Token))
        {
            await SaveOnlineLoginAsync(response, userName, password);
            await RecordSharedDeviceLoginAsync(response, userName, cancellationToken);
            return new LoginAttempt(LoginOutcome.Success);
        }

        if (!response.NetworkUnavailable)
        {
            return new LoginAttempt(
                LoginOutcome.Rejected,
                response.Error ?? Texts.Get("Login_Failed"));
        }

        var (result, credential) = await _offlineLoginService.VerifyAsync(userName, password);

        return result switch
        {
            OfflineLoginResult.Success when credential is not null =>
                await StartOfflineSessionAsync(credential),
            OfflineLoginResult.Expired =>
                new LoginAttempt(LoginOutcome.OfflineExpired, Texts.Get("Login_OfflineExpired")),
            OfflineLoginResult.NoCredential =>
                new LoginAttempt(
                    LoginOutcome.OfflineUnavailable,
                    Texts.Get("Login_OfflineUnavailable")),
            OfflineLoginResult.LockedOut =>
                new LoginAttempt(
                    LoginOutcome.Rejected,
                    Texts.Format(
                        "Login_OfflineLockedFormat",
                        Math.Max(1, (int)Math.Ceiling(
                            (_offlineLoginService.LastLockout ?? TimeSpan.Zero).TotalMinutes)))),
            _ => new LoginAttempt(LoginOutcome.Rejected, Texts.Get("Login_OfflineWrongCredentials"))
        };
    }

    /// <summary>
    /// Anmeldung per Fingerabdruck oder Gesichtserkennung.
    /// </summary>
    /// <remarks>
    /// Mit Verbindung endet das in einer vollwertigen Sitzung, ohne Verbindung
    /// im Offline-Betrieb. Wird das Geraete-Token vom Server zurueckgewiesen -
    /// widerrufen, Benutzer deaktiviert, Passwort geaendert -, loescht die App
    /// es und verlangt wieder das Passwort.
    /// </remarks>
    public async Task<LoginAttempt> SignInWithBiometricsAsync(
        CancellationToken cancellationToken = default)
    {
        // Auf einem geteilten Geraet gehoert das Gesicht dem, der es
        // eingerichtet hat - nicht dem Kollegen, der gerade davor steht.
        if (await _sharedDevice.IsEnabledAsync() ||
            await _biometricService.GetAvailabilityAsync() != BiometricAvailability.Available)
        {
            return new LoginAttempt(
                LoginOutcome.BiometricUnavailable,
                Texts.Get("Biometric_Unavailable"));
        }

        // Ohne Geraete-Token keine Anmeldung per Biometrie - auch nicht offline.
        // Vorher genuegte dort der Offline-Nachweis, den jede Anmeldung mit
        // Passwort anlegt. Damit liess sich die App per Fingerabdruck oder
        // Gesicht oeffnen, obwohl die biometrische Anmeldung nie eingeschaltet
        // oder ihr Token abgelaufen war.
        if (!await _deviceTokenStore.HasTokenAsync())
        {
            return new LoginAttempt(
                LoginOutcome.NotConfigured,
                Texts.Get("Biometric_NotConfigured"));
        }

        var unlock = await UnlockDeviceTokenAsync(Texts.Get("Biometric_Reason"), cancellationToken);

        if (unlock.Status == VaultReadStatus.Invalidated)
        {
            return new LoginAttempt(
                LoginOutcome.NotConfigured,
                Texts.Get("Biometric_Invalidated"));
        }

        if (unlock.Status != VaultReadStatus.Success || unlock.Secret is not { } deviceToken)
        {
            return new LoginAttempt(LoginOutcome.BiometricFailed);
        }

        {
            var response = await _authClient.RefreshAsync(deviceToken, cancellationToken);

            if (response.Success && !string.IsNullOrWhiteSpace(response.Token))
            {
                await _sessionService.SaveLoginAsync(
                    response,
                    await _deviceTokenStore.GetUserNameAsync() ?? "");

                await _deviceTokenStore.UpdateExpiryAsync(response.DeviceTokenExpiresUtc);
                await _offlineLoginService.TouchAsync();

                return new LoginAttempt(LoginOutcome.Success);
            }

            if (!response.NetworkUnavailable)
            {
                // Widerrufen, Benutzer gesperrt oder Passwort geaendert: Dann
                // darf auch der Offline-Nachweis nicht mehr gelten. Er traegt
                // womoeglich ein Passwort, das am Server nicht mehr gilt, oder
                // gehoert einem Konto, das gar nicht mehr hinein soll.
                _deviceTokenStore.Clear();
                _offlineLoginService.Clear();

                return new LoginAttempt(
                    LoginOutcome.Rejected,
                    response.Error ?? Texts.Get("Biometric_Revoked"));
            }
        }

        var (result, credential) = await _offlineLoginService.UnlockAsync();

        return result switch
        {
            OfflineLoginResult.Success when credential is not null =>
                await StartOfflineSessionAsync(credential),
            OfflineLoginResult.Expired =>
                new LoginAttempt(LoginOutcome.OfflineExpired, Texts.Get("Login_OfflineExpired")),
            _ => new LoginAttempt(
                LoginOutcome.OfflineUnavailable,
                Texts.Get("Login_OfflineUnavailable"))
        };
    }

    /// <summary>
    /// Holt das Geraete-Token hinter der Biometrie hervor.
    /// </summary>
    /// <remarks>
    /// Liegt es geschuetzt, ist die Abfrage des Schluesselbunds selbst die
    /// Biometrie-Pruefung. Ein Token aus einer frueheren Version liegt noch
    /// ungeschuetzt: Dann pruefen wie bisher und es danach in den
    /// geschuetzten Speicher legen.
    /// </remarks>
    private async Task<VaultReadResult> UnlockDeviceTokenAsync(
        string reason,
        CancellationToken cancellationToken)
    {
        if (await _deviceTokenStore.IsProtectedAsync())
        {
            return await _deviceTokenStore.UnlockAsync(reason, cancellationToken);
        }

        if (await _deviceTokenStore.GetTokenAsync() is not { } plainToken)
        {
            return new VaultReadResult(VaultReadStatus.Invalidated);
        }

        if (!await _biometricService.AuthenticateAsync(reason, cancellationToken))
        {
            return new VaultReadResult(VaultReadStatus.Cancelled);
        }

        await _deviceTokenStore.ProtectAsync(plainToken);

        return new VaultReadResult(VaultReadStatus.Success, plainToken);
    }

    /// <summary>
    /// Zeigt die Loginseite den Knopf fuer die biometrische Anmeldung?
    /// </summary>
    public async Task<bool> IsBiometricSignInReadyAsync()
    {
        if (await _sharedDevice.IsEnabledAsync() ||
            await _biometricService.GetAvailabilityAsync() != BiometricAvailability.Available)
        {
            return false;
        }

        return await _deviceTokenStore.HasTokenAsync();
    }

    public Task<string?> GetBiometricUserNameAsync()
    {
        return _deviceTokenStore.GetUserNameAsync();
    }

    public Task<BiometricAvailability> GetBiometricAvailabilityAsync()
    {
        return _biometricService.GetAvailabilityAsync();
    }

    public Task<BiometricMethod> GetBiometricMethodAsync()
    {
        return _biometricService.GetMethodAsync();
    }

    public Task<bool> IsBiometricLoginEnabledAsync()
    {
        return _deviceTokenStore.HasTokenAsync();
    }

    public Task<DateTime?> GetDeviceTokenExpiryAsync()
    {
        return _deviceTokenStore.GetExpiresUtcAsync();
    }

    /// <summary>
    /// Bis wann auf diesem Geraet ohne Verbindung gearbeitet werden kann.
    /// </summary>
    public async Task<DateTime?> GetOfflineValidUntilAsync()
    {
        return (await _offlineLoginService.GetAsync())?.ValidUntilUtc;
    }

    /// <summary>
    /// Schaltet die biometrische Anmeldung fuer dieses Geraet ein.
    /// </summary>
    /// <remarks>
    /// Nur aus einer laufenden Sitzung heraus moeglich: Das Geraete-Token
    /// bekommt nur, wer gerade sein Passwort eingegeben hat. Die
    /// Biometrie-Abfrage davor stellt sicher, dass der Finger auch dem
    /// Angemeldeten gehoert und nicht dem Kollegen, dem das Geraet kurz in
    /// die Hand gedrueckt wurde.
    /// </remarks>
    public async Task<LoginAttempt> EnableBiometricLoginAsync(
        CancellationToken cancellationToken = default)
    {
        var availability = await _biometricService.GetAvailabilityAsync();

        if (availability != BiometricAvailability.Available)
        {
            return new LoginAttempt(
                LoginOutcome.BiometricUnavailable,
                availability == BiometricAvailability.NotEnrolled
                    ? Texts.Get("Biometric_NotEnrolled")
                    : Texts.Get("Biometric_Unavailable"));
        }

        if (await _sharedDevice.IsEnabledAsync())
        {
            return new LoginAttempt(
                LoginOutcome.BiometricUnavailable,
                Texts.Get("Shared_BiometricOff"));
        }

        if (!await _sessionService.HasValidSessionAsync())
        {
            return new LoginAttempt(
                LoginOutcome.NotConfigured,
                Texts.Get("Biometric_NeedsSession"));
        }

        if (!await _biometricService.AuthenticateAsync(
                Texts.Get("Biometric_EnableReason"),
                cancellationToken))
        {
            return new LoginAttempt(LoginOutcome.BiometricFailed);
        }

        var response = await _authClient.RequestDeviceTokenAsync(cancellationToken);

        if (!response.Success || string.IsNullOrWhiteSpace(response.DeviceToken))
        {
            return new LoginAttempt(
                LoginOutcome.Failed,
                response.Error ?? Texts.Get("Biometric_EnableFailed"));
        }

        // Der Benutzername kommt aus dem Offline-Nachweis, nicht aus dem
        // Anzeigenamen: Auf der Loginseite steht er spaeter im Eingabefeld,
        // und "Max Mustermann" liesse sich dort nicht anmelden. Fehlt er,
        // bleibt das Feld leer.
        var userName = (await _offlineLoginService.GetAsync())?.UserName ?? "";

        await _deviceTokenStore.SaveAsync(
            response.DeviceToken,
            response.ExpiresUtc,
            userName);

        return new LoginAttempt(LoginOutcome.Success);
    }

    /// <summary>
    /// Schaltet die biometrische Anmeldung wieder ab und zieht das Token am
    /// Server zurueck.
    /// </summary>
    /// <remarks>
    /// Lokal geloescht wird in jedem Fall. Ohne Verbindung bleibt das Token am
    /// Server zwar stehen, nuetzt aber niemandem mehr, weil es hier nicht mehr
    /// liegt - und laeuft von allein ab.
    /// </remarks>
    public async Task DisableBiometricLoginAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _authClient.RevokeDeviceTokenAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Geraete-Token konnte nicht widerrufen werden: " + ex);
        }

        _deviceTokenStore.Clear();
    }

    /// <summary>
    /// Abmelden auf ausdruecklichen Wunsch.
    /// </summary>
    /// <param name="keepPasswordlessSignIn">
    /// Geraete-Token und Offline-Nachweis behalten, sodass die naechste
    /// Anmeldung wieder per Biometrie geht.
    /// </param>
    /// <remarks>
    /// Die Entscheidung gehoert dem Benutzer und wird deshalb hier
    /// hereingereicht statt hier getroffen. Beide Faelle kommen vor: Auf einem
    /// Standgeraet, das reihum geht, muss die Anmeldung ohne Passwort mit dem
    /// Abmelden verschwinden - sonst liesse der naechste Finger den Kollegen
    /// in ein fremdes Konto. Auf dem eigenen Geraet ist das Abmelden dagegen
    /// der uebliche Weg zur Loginseite, und die eben erst eingeschaltete
    /// Biometrie still wieder abzuraeumen, macht sie unbenutzbar.
    /// </remarks>
    /// <returns>Falsch, wenn der Server die Abmeldung nicht bestaetigt hat.</returns>
    public async Task<bool> SignOutAsync(
        bool keepPasswordlessSignIn,
        CancellationToken cancellationToken = default)
    {
        var token = await _sessionService.GetTokenAsync();
        var revokedDeviceToken = true;

        if (!keepPasswordlessSignIn)
        {
            // Der Widerruf braucht die noch laufende Sitzung, also vor
            // EndSession.
            if (await _deviceTokenStore.HasTokenAsync())
            {
                revokedDeviceToken = await _authClient.RevokeDeviceTokenAsync(cancellationToken);
            }

            _deviceTokenStore.Clear();
            _offlineLoginService.Clear();
        }

        _sessionService.EndSession();

        if (string.IsNullOrWhiteSpace(token))
        {
            return true;
        }

        var revokedSession = await _authClient.RevokeSessionAsync(token);

        return revokedSession && revokedDeviceToken;
    }

    /// <summary>
    /// Entwertet die Anmeldung ohne Passwort nach einem Passwortwechsel.
    /// </summary>
    /// <remarks>
    /// Der Offline-Nachweis haengt am alten Passwort und wuerde es sonst
    /// weiter akzeptieren. Die Geraete-Token zieht der Server beim Wechsel
    /// selbst zurueck; lokal muessen sie trotzdem weg, sonst laeuft der
    /// naechste Versuch in eine unnoetige Fehlermeldung.
    /// </remarks>
    public void ForgetPasswordlessSignIn()
    {
        _deviceTokenStore.Clear();
        _offlineLoginService.Clear();
    }

    /// <summary>
    /// Versucht, aus einer Offline-Sitzung wieder eine echte zu machen.
    /// </summary>
    /// <remarks>
    /// Ohne erneute Biometrie-Abfrage, und das ist richtig so: Die App ist zu
    /// diesem Zeitpunkt bereits entsperrt. Hier wird nur nachgeholt, was ohne
    /// Netz nicht ging.
    /// </remarks>
    public async Task<bool> TryRestoreServerSessionAsync(
        CancellationToken cancellationToken = default)
    {
        if (!await _sessionService.IsOfflineSessionAsync() ||
            !await _sessionService.IsUnlockedAsync())
        {
            return false;
        }

        if (await _sharedDevice.IsEnabledAsync())
        {
            return await TryRestoreSharedDeviceSessionAsync(cancellationToken);
        }

        if (await _deviceTokenStore.GetTokenAsync() is not { } deviceToken)
        {
            return false;
        }

        var response = await _authClient.RefreshAsync(deviceToken, cancellationToken);

        if (!response.Success || string.IsNullOrWhiteSpace(response.Token))
        {
            if (!response.NetworkUnavailable)
            {
                _deviceTokenStore.Clear();
            }

            return false;
        }

        await _sessionService.SaveLoginAsync(
            response,
            await _deviceTokenStore.GetUserNameAsync() ?? "");

        await _deviceTokenStore.UpdateExpiryAsync(response.DeviceTokenExpiresUtc);
        await _offlineLoginService.TouchAsync();

        return true;
    }

    private async Task<bool> TryRestoreSharedDeviceSessionAsync(CancellationToken cancellationToken)
    {
        if (await _sessionService.GetUserIdAsync() is not int userId ||
            await _sharedDevice.GetAsync(userId) is not { DeviceToken: { } deviceToken } account)
        {
            return false;
        }

        var response = await _authClient.RefreshAsync(deviceToken, cancellationToken);

        if (!response.Success || string.IsNullOrWhiteSpace(response.Token))
        {
            if (!response.NetworkUnavailable)
            {
                await _sharedDevice.ForgetDeviceTokenAsync(userId);
            }

            return false;
        }

        // Der Offline-Nachweis gehoert womoeglich einem Kollegen; seine Frist
        // wird hier deshalb nicht verlaengert.
        await _sessionService.SaveLoginAsync(response, account.UserName);
        await _sharedDevice.UpdateDeviceTokenExpiryAsync(userId, response.DeviceTokenExpiresUtc);

        return true;
    }

    // ---- Geteiltes Geraet ----

    /// <summary>
    /// Anmeldung mit der Geraete-PIN eines Benutzers aus der Auswahl.
    /// </summary>
    /// <remarks>
    /// Mit Verbindung holt das Geraete-Token des Benutzers eine echte
    /// Sitzung, ohne Verbindung geht die App offline auf - gestuetzt auf die
    /// letzte Anmeldung mit Passwort, hoechstens 7 Tage alt.
    /// </remarks>
    public async Task<LoginAttempt> SignInWithPinAsync(
        int userId,
        string pin,
        CancellationToken cancellationToken = default)
    {
        if (!await _sharedDevice.IsEnabledAsync())
        {
            return new LoginAttempt(LoginOutcome.NotConfigured, Texts.Get("Pin_NotSet"));
        }

        var check = await _sharedDevice.VerifyPinAsync(userId, pin);

        switch (check.Result)
        {
            case PinCheckResult.WrongPin:
                return new LoginAttempt(
                    LoginOutcome.Rejected,
                    Texts.Format("Pin_WrongFormat", check.RemainingAttempts));
            case PinCheckResult.Locked:
                return new LoginAttempt(LoginOutcome.Rejected, Texts.Get("Pin_Locked"));
            case PinCheckResult.Expired:
                return new LoginAttempt(LoginOutcome.OfflineExpired, Texts.Get("Pin_Expired"));
            case PinCheckResult.NoPin:
                return new LoginAttempt(LoginOutcome.NotConfigured, Texts.Get("Pin_NotSet"));
        }

        var account = check.Account!;

        if (account.DeviceToken is { } deviceToken)
        {
            var response = await _authClient.RefreshAsync(deviceToken, cancellationToken);

            if (response.Success && !string.IsNullOrWhiteSpace(response.Token))
            {
                await _sessionService.SaveLoginAsync(response, account.UserName);
                await _sharedDevice.UpdateDeviceTokenExpiryAsync(userId, response.DeviceTokenExpiresUtc);

                return new LoginAttempt(LoginOutcome.Success);
            }

            if (!response.NetworkUnavailable)
            {
                await _sharedDevice.ForgetDeviceTokenAsync(userId);

                return new LoginAttempt(
                    LoginOutcome.Rejected,
                    response.Error ?? Texts.Get("Pin_Revoked"));
            }
        }

        return await StartOfflineSessionAsync(new OfflineLoginCredential
        {
            UserName = account.UserName,
            UserId = account.UserId,
            DisplayName = account.DisplayName,
            IsAdmin = account.IsAdmin,
            LastOnlineLoginUtc = account.LastPasswordLoginUtc
        });
    }

    /// <summary>
    /// Schaltet den Modus "Geteiltes Geraet" um - nur fuer Admins mit
    /// Verbindung zum Server.
    /// </summary>
    /// <remarks>
    /// Admin heisst: Der Server hat es bei dieser Sitzung gemeldet. Nach einer
    /// Offline-Entsperrung stammt das Kennzeichen aus einem bis zu 7 Tage alten
    /// Nachweis; das reicht fuer diese Entscheidung nicht.
    /// </remarks>
    public async Task<LoginAttempt> SetSharedDeviceModeAsync(
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        if (!await _sessionService.HasValidSessionAsync() ||
            await _sessionService.IsOfflineSessionAsync())
        {
            return new LoginAttempt(LoginOutcome.NotConfigured, Texts.Get("Shared_NeedsOnline"));
        }

        if (!await _sessionService.IsAdminAsync())
        {
            return new LoginAttempt(LoginOutcome.Rejected, Texts.Get("Shared_AdminOnly"));
        }

        if (!enabled)
        {
            await _sharedDevice.SetEnabledAsync(false);
            return new LoginAttempt(LoginOutcome.Success);
        }

        // Face ID gehoert nicht auf ein Geraet, das reihum geht.
        await DisableBiometricLoginAsync(cancellationToken);
        await _sharedDevice.SetEnabledAsync(true);

        // Der Admin selbst wird der erste Benutzer des Geraets. Den
        // Benutzernamen kennt nur der Offline-Nachweis seiner letzten
        // Anmeldung mit Passwort.
        if (await _sessionService.GetUserIdAsync() is int userId)
        {
            var credential = await _offlineLoginService.GetAsync();
            await _sharedDevice.RecordPasswordLoginAsync(
                userId,
                credential?.UserId == userId ? credential.UserName : "",
                await _sessionService.GetDisplayNameAsync(),
                isAdmin: true);
            await EnsureSharedDeviceTokenAsync(cancellationToken);
        }

        return new LoginAttempt(LoginOutcome.Success);
    }

    /// <summary>
    /// Holt fuer den Angemeldeten ein Geraete-Token, falls ihm noch keines
    /// gehoert. Ohne Token blieben seine Leads nach dem Abmelden liegen.
    /// </summary>
    /// <param name="renew">
    /// Auch ein vorhandenes ersetzen. Das alte bleibt stehen, bis das neue da ist.
    /// </param>
    public async Task EnsureSharedDeviceTokenAsync(
        CancellationToken cancellationToken = default,
        bool renew = false)
    {
        try
        {
            if (!await _sharedDevice.IsEnabledAsync() ||
                !await _sessionService.HasValidSessionAsync() ||
                await _sessionService.MustChangePasswordAsync() ||
                await _sessionService.GetUserIdAsync() is not int userId ||
                await _sharedDevice.GetAsync(userId) is not { } account ||
                (account.DeviceToken is not null && !renew))
            {
                return;
            }

            var response = await _authClient.RequestDeviceTokenAsync(cancellationToken);

            if (response.Success && !string.IsNullOrWhiteSpace(response.DeviceToken))
            {
                await _sharedDevice.SaveDeviceTokenAsync(userId, response.DeviceToken, response.ExpiresUtc);
            }
        }
        catch (Exception ex)
        {
            // Der naechste Start versucht es wieder. Die Anmeldung selbst steht.
            Debug.WriteLine("Geraete-Token fuer geteiltes Geraet fehlt: " + ex);
        }
    }

    /// <summary>
    /// Muss der Angemeldete auf diesem Geraet noch eine PIN vergeben?
    /// </summary>
    public async Task<bool> NeedsDevicePinAsync() =>
        await _sessionService.GetUserIdAsync() is int userId &&
        !await _sessionService.MustChangePasswordAsync() &&
        await _sharedDevice.NeedsPinAsync(userId);

    public async Task<DevicePinProblem> SetDevicePinAsync(string pin)
    {
        if (await _sessionService.GetUserIdAsync() is not int userId)
        {
            return DevicePinProblem.Length;
        }

        return await _sharedDevice.SetPinAsync(userId, pin);
    }

    private async Task RecordSharedDeviceLoginAsync(
        MobileLoginResponse response,
        string userName,
        CancellationToken cancellationToken)
    {
        if (!await _sharedDevice.IsEnabledAsync() || response.UserId is not int userId)
        {
            return;
        }

        await _sharedDevice.RecordPasswordLoginAsync(
            userId,
            userName,
            response.DisplayName ?? userName,
            response.IsAdmin);

        // Ein frisches Token bei jeder Anmeldung mit Passwort: Das alte hat
        // der Server womoeglich zurueckgezogen, etwa nach einem Passwortwechsel.
        await EnsureSharedDeviceTokenAsync(cancellationToken, renew: true);
    }

    private async Task SaveOnlineLoginAsync(
        MobileLoginResponse response,
        string userName,
        string password)
    {
        await _sessionService.SaveLoginAsync(response, userName);

        // Solange das Passwort noch gewechselt werden muss, ist es kein
        // Passwort, mit dem sich spaeter jemand offline anmelden soll.
        if (response.MustChangePassword || response.UserId is not int userId)
        {
            return;
        }

        await _offlineLoginService.SaveAsync(
            userName,
            password,
            userId,
            response.DisplayName ?? userName,
            response.IsAdmin);
    }

    private async Task<LoginAttempt> StartOfflineSessionAsync(OfflineLoginCredential credential)
    {
        await _sessionService.SaveOfflineSessionAsync(credential);

        return new LoginAttempt(
            LoginOutcome.OfflineUnlocked,
            Texts.Format(
                "Login_OfflineUnlockedFormat",
                credential.ValidUntilUtc.ToLocalTime().ToString("dd.MM.yyyy")));
    }
}
