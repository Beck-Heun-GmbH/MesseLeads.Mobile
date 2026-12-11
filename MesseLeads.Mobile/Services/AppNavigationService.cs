using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

public sealed class AppNavigationService : INavigationService
{
    public Task GoToHomeAsync() => Shell.Current.GoToAsync("//home");
    public Task GoToLoginAsync() => Shell.Current.GoToAsync("//login");
    public Task GoToTradeFairSelectionAsync() => Shell.Current.GoToAsync("//trade-fair-selection");
    public Task GoToNewLeadStartAsync() => Shell.Current.GoToAsync("new-lead-start");
    public Task GoToDraftsAsync() => Shell.Current.GoToAsync("drafts");
    public Task GoToHistoryAsync()
    {
        // Ueber das Menue aufgerufen: immer die vollstaendige Liste.
        LeadListFilterState.Clear();

        return Shell.Current.GoToAsync("history");
    }

    public Task GoToHistoryAsync(IReadOnlyList<Guid> localLeadIds, string caption)
    {
        LeadListFilterState.Set(localLeadIds, caption);

        return Shell.Current.GoToAsync("history");
    }

    public Task GoToSyncAsync() => Shell.Current.GoToAsync("sync");
    public Task GoToSettingsAsync() => Shell.Current.GoToAsync("settings");

    public Task GoToLeadWizardAsync(Guid? localLeadId = null, LeadStartMode startMode = LeadStartMode.Photo)
    {
        LeadWizardRouteState.LocalLeadId = localLeadId;
        LeadWizardRouteState.StartMode = startMode;

        return Shell.Current.GoToAsync("lead-wizard");
    }

    public Task ReplaceLeadWizardAsync(Guid localLeadId)
    {
        LeadWizardRouteState.LocalLeadId = localLeadId;
        LeadWizardRouteState.StartMode = LeadStartMode.Manual;

        // ".." nimmt den offenen Wizard vom Stapel, sonst laege er unter dem
        // neuen und "Zurueck" fuehrte in einen verworfenen Entwurf.
        return Shell.Current.GoToAsync("../lead-wizard");
    }

    public Task GoToChangePasswordAsync()
    {
        return Shell.Current.GoToAsync("//change-password");
    }

    public Task GoToDevicePinAsync()
    {
        return Shell.Current.GoToAsync("//device-pin");
    }

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}

public static class LeadWizardRouteState
{
    public static Guid? LocalLeadId { get; set; }
    public static LeadStartMode StartMode { get; set; } = LeadStartMode.Photo;
}

/// <summary>
/// Einschraenkung der Lead-Liste auf eine feste Menge von Leads.
/// </summary>
/// <remarks>
/// Gesetzt beim Sprung aus dem Synchronisationsverlauf, wenn ein Lauf mehrere
/// Leads umfasste. Der Filter bleibt stehen, bis er aufgehoben oder die Liste
/// ueber das Menue geoeffnet wird - sonst waere er nach dem ersten Blick in
/// einen Lead und zurueck schon wieder weg.
/// </remarks>
public static class LeadListFilterState
{
    public static IReadOnlyList<Guid>? LocalLeadIds { get; private set; }

    public static string? Caption { get; private set; }

    public static bool IsActive => LocalLeadIds is { Count: > 0 };

    public static void Set(IReadOnlyList<Guid> localLeadIds, string caption)
    {
        LocalLeadIds = localLeadIds;
        Caption = caption;
    }

    public static void Clear()
    {
        LocalLeadIds = null;
        Caption = null;
    }
}
