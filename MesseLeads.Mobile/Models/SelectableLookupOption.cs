using CommunityToolkit.Mvvm.ComponentModel;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Eine einzelne Option einer Mehrfachauswahl. Jede gewählte Option wird als
/// eigene Auswahl gespeichert - genauso, wie der Server sie vom Portal entgegennimmt.
/// </summary>
public partial class SelectableLookupOption : ObservableObject
{
    public string Value { get; set; } = "";

    /// <summary>Eintrag, zu dem die Option gehört.</summary>
    public SelectableLookupItem? Owner { get; set; }

    [ObservableProperty]
    private bool isSelected;
}
