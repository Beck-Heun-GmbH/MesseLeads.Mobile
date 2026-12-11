using System.Diagnostics;
using MesseLeads.Mobile.Services.DeviceAccess;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Laedt auf einem geteilten Geraet die Leads der Kollegen hoch - jeden mit
/// dem Geraete-Token seines Besitzers.
/// </summary>
/// <remarks>
/// Der Server ordnet einen Lead dem Benutzer des Tokens zu. Mit dem Token
/// des gerade Angemeldeten gingen fremde Leads also unter falschem Namen
/// raus. Deshalb holt dieser Dienst fuer jeden Besitzer offener Leads eine
/// kurze eigene Sitzung, laedt hoch und meldet sie gleich wieder ab.
///
/// Das laeuft bei jeder Verbindung, auch wenn niemand angemeldet ist.
/// </remarks>
public sealed class SharedDeviceUploadService
{
    private readonly SharedDeviceService _sharedDevice;
    private readonly LocalLeadService _localLeadService;
    private readonly LeadSyncService _leadSyncService;
    private readonly MobileAuthClient _authClient;
    private readonly AuthSessionService _sessionService;
    private readonly INetworkState _network;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SharedDeviceUploadService(
        SharedDeviceService sharedDevice,
        LocalLeadService localLeadService,
        LeadSyncService leadSyncService,
        MobileAuthClient authClient,
        AuthSessionService sessionService,
        INetworkState network)
    {
        _sharedDevice = sharedDevice;
        _localLeadService = localLeadService;
        _leadSyncService = leadSyncService;
        _authClient = authClient;
        _sessionService = sessionService;
        _network = network;
    }

    /// <returns>Wie viele Leads hochgegangen sind.</returns>
    public async Task<int> UploadOtherUsersAsync(CancellationToken cancellationToken = default)
    {
        // Laeuft schon einer, ist dieser Anlass erledigt.
        if (!await _gate.WaitAsync(0, cancellationToken))
        {
            return 0;
        }

        try
        {
            var accounts = await _sharedDevice.GetAccountsAsync();
            if (accounts.Count == 0)
            {
                return 0;
            }

            var owners = await _localLeadService.GetOwnersWithPendingWorkAsync();

            // Die eigenen Leads des Angemeldeten laedt der normale Lauf mit
            // seiner Sitzung hoch. Ohne Sitzung - offline entsperrt oder gar
            // nicht angemeldet - gehoeren sie hierher.
            var signedInOwner = await _sessionService.HasValidSessionAsync()
                ? await _sessionService.GetOwnerKeyAsync()
                : null;

            var uploaded = 0;

            if (owners.Count > 0 && await _network.HasInternetAsync())
            {
                foreach (var account in accounts)
                {
                    if (account.DeviceToken is not { Length: > 0 } deviceToken ||
                        !owners.Contains(account.OwnerKey) ||
                        account.OwnerKey == signedInOwner)
                    {
                        continue;
                    }

                    var response = await _authClient.RefreshAsync(deviceToken, cancellationToken);

                    if (!response.Success || string.IsNullOrWhiteSpace(response.Token))
                    {
                        if (response.NetworkUnavailable)
                        {
                            break;
                        }

                        // Widerrufen, gesperrt oder Passwort geaendert: Die
                        // Leads bleiben liegen, bis sich der Besitzer hier
                        // wieder mit Passwort anmeldet.
                        await _sharedDevice.ForgetDeviceTokenAsync(account.UserId);
                        continue;
                    }

                    await _sharedDevice.UpdateDeviceTokenExpiryAsync(account.UserId, response.DeviceTokenExpiresUtc);

                    try
                    {
                        var result = await _leadSyncService.SyncOwnerInBackgroundAsync(
                            account.OwnerKey,
                            response.Token,
                            cancellationToken);
                        uploaded += result.Synced;
                    }
                    finally
                    {
                        await _authClient.RevokeSessionAsync(response.Token);
                    }
                }
            }

            await _sharedDevice.PruneAsync(await _localLeadService.GetOwnersWithPendingWorkAsync());

            return uploaded;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Leads der Kollegen konnten nicht hochgeladen werden: " + ex);
            return 0;
        }
        finally
        {
            _gate.Release();
        }
    }
}
