using CommunityToolkit.Mvvm.ComponentModel;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Eine einzelne Option einer Mehrfachauswahl. Jede gewählte Option wird als
/// eigene Auswahl gespeichert - genauso, wie der Server sie vom Portal entgegennimmt.
/// </summary>
public partial class SelectableLookupOption : ObservableObject
{
    public string Value { get; set; } = "";

    /// <summary>Englische Fassung der Option, falls am Server gepflegt.</summary>
    public string? ValueEn { get; set; }

    /// <summary>
    /// Angezeigt wird die aktive Sprache, gespeichert immer <see cref="Value"/>:
    /// der Server kennt die Auswahl unter dem deutschen Text.
    /// </summary>
    public string DisplayValue => LocalizationService.Current.Localize(Value, ValueEn);

    /// <summary>Eintrag, zu dem die Option gehört.</summary>
    public SelectableLookupItem? Owner { get; set; }

    [ObservableProperty]
    private bool isSelected;

    /// <summary>Was ein Bildschirmleser vorliest: der Wert und ob er gewaehlt ist.</summary>
    public string AccessibilityText => LocalizationService.Current.Format(
        IsSelected ? "A11y_SelectedFormat" : "A11y_NotSelectedFormat", DisplayValue);

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(AccessibilityText));
}
