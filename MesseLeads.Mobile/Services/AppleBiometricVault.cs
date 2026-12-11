#if IOS || MACCATALYST
using Foundation;
using LocalAuthentication;
using MesseLeads.Mobile.Localization;
using Security;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Schluesselbund-Eintrag, den iOS nur nach Face ID oder Touch ID herausgibt.
/// </summary>
/// <remarks>
/// <para>
/// BiometryCurrentSet bindet den Eintrag an die Gesichter und Finger, die
/// beim Ablegen hinterlegt waren. Kommt eines hinzu, wird er unlesbar. Das ist
/// gewollt: Sonst koennte, wer den Geraetecode kennt, sein eigenes Gesicht
/// eintragen und damit die Anmeldung uebernehmen.
/// </para>
/// <para>
/// WhenPasscodeSetThisDeviceOnly: Der Eintrag verlaesst das Geraet nie, auch
/// nicht ueber ein Backup, und verschwindet, wenn der Geraetecode entfernt
/// wird.
/// </para>
/// <para>
/// Laesst sich nur auf einem echten Geraet vollstaendig pruefen; der
/// Simulator kennt die Bindung an die hinterlegten Merkmale nicht.
/// </para>
/// </remarks>
public sealed class AppleBiometricVault : IBiometricVault
{
    private const string Service = "de.beckheun.messeleads.biometric";
    private const string Account = "device_login_token";

    public bool IsSupported => true;

    public Task<bool> SaveAsync(string secret)
    {
        return Task.Run(() =>
        {
            try
            {
                Delete();

                using var access = new SecAccessControl(
                    SecAccessible.WhenPasscodeSetThisDeviceOnly,
                    SecAccessControlCreateFlags.BiometryCurrentSet);

                var record = new SecRecord(SecKind.GenericPassword)
                {
                    Service = Service,
                    Account = Account,
                    AccessControl = access,
                    ValueData = NSData.FromString(secret, NSStringEncoding.UTF8)
                };

                return SecKeyChain.Add(record) == SecStatusCode.Success;
            }
            catch (Exception)
            {
                return false;
            }
        });
    }

    public Task<VaultReadResult> ReadAsync(string reason, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            using var context = new LAContext
            {
                LocalizedReason = reason,
                LocalizedCancelTitle = LocalizationService.Current.Get("Common_Cancel"),
                // Kein Ausweichen auf den Geraetecode: Der Eintrag ist an die
                // Biometrie gebunden, der Code wuerde ihn ohnehin nicht oeffnen.
                LocalizedFallbackTitle = ""
            };

            using var registration = cancellationToken.Register(() => context.Invalidate());

            var query = new SecRecord(SecKind.GenericPassword)
            {
                Service = Service,
                Account = Account,
                AuthenticationContext = context
            };

            try
            {
                var data = SecKeyChain.QueryAsData(query, false, out var status);

                return status switch
                {
                    SecStatusCode.Success when data is not null =>
                        new VaultReadResult(VaultReadStatus.Success, NSString.FromData(data, NSStringEncoding.UTF8)?.ToString()),
                    SecStatusCode.ItemNotFound => new VaultReadResult(VaultReadStatus.Invalidated),
                    SecStatusCode.UserCanceled => new VaultReadResult(VaultReadStatus.Cancelled),
                    _ => new VaultReadResult(VaultReadStatus.Failed)
                };
            }
            catch (Exception)
            {
                return new VaultReadResult(VaultReadStatus.Failed);
            }
        });
    }

    public void Delete()
    {
        try
        {
            SecKeyChain.Remove(new SecRecord(SecKind.GenericPassword)
            {
                Service = Service,
                Account = Account
            });
        }
        catch (Exception)
        {
            // Nichts da ist auch geloescht.
        }
    }
}
#endif
