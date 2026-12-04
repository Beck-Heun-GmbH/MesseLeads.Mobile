using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

public partial class SelectableLookupItem : ObservableObject
{
    public string Group { get; set; } = "";

    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Englische Bezeichnung, falls am Server gepflegt.</summary>
    public string? LabelEn { get; set; }

    /// <summary>Bezeichnung in der aktiven Sprache.</summary>
    public string DisplayLabel => LocalizationService.Current.Localize(Label, LabelEn);

    /// <summary>0 = Mehrfachauswahl, 1 = Entweder-oder, 2 = Textfeld.</summary>
    public int FieldType { get; set; }

    public string? OptionA { get; set; }

    public string? OptionAEn { get; set; }

    public string? OptionB { get; set; }

    public string? OptionBEn { get; set; }

    /// <summary>Erste Option in der aktiven Sprache; gespeichert wird <see cref="OptionA"/>.</summary>
    public string DisplayOptionA => LocalizationService.Current.Localize(OptionA, OptionAEn);

    /// <summary>Zweite Option in der aktiven Sprache; gespeichert wird <see cref="OptionB"/>.</summary>
    public string DisplayOptionB => LocalizationService.Current.Localize(OptionB, OptionBEn);

    /// <summary>Frei definierbare Optionen der Mehrfachauswahl (vom Server gepflegt).</summary>
    public ObservableCollection<SelectableLookupOption> Options { get; } = [];

    /// <summary>
    /// Der Bereich lässt höchstens einen gewählten Eintrag zu. Dann zählt nur,
    /// ob der Eintrag gewählt ist - der Feldtyp wird wie am Server ignoriert.
    /// </summary>
    public bool IsSingleSelection { get; set; }

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OptionAChosen))]
    [NotifyPropertyChangedFor(nameof(OptionBChosen))]
    private string? selectedOption;

    [ObservableProperty]
    private string? textValue;

    public bool HasOptions => Options.Count > 0;

    // Rendering-Steuerung je Feldtyp
    public bool ShowSimpleSelection => IsSingleSelection || (FieldType == 0 && !HasOptions);
    public bool ShowOptions => !IsSingleSelection && FieldType == 0 && HasOptions;
    public bool ShowEitherOr => !IsSingleSelection && FieldType == 1;
    public bool ShowText => !IsSingleSelection && FieldType == 2;

    public bool OptionAChosen => !string.IsNullOrEmpty(SelectedOption) && SelectedOption == OptionA;
    public bool OptionBChosen => !string.IsNullOrEmpty(SelectedOption) && SelectedOption == OptionB;

    /// <summary>
    /// Übernimmt die Optionen des Stammdatensatzes. Die englische Liste ist
    /// stellengleich; fehlt an einer Stelle etwas, bleibt dort der deutsche Text.
    /// </summary>
    public void SetOptions(IEnumerable<string> options, IReadOnlyList<string>? optionsEn = null)
    {
        Options.Clear();

        var index = 0;

        foreach (var option in options)
        {
            var english = optionsEn is not null && index < optionsEn.Count ? optionsEn[index] : null;

            Options.Add(new SelectableLookupOption
            {
                Value = option,
                ValueEn = string.IsNullOrWhiteSpace(english) ? null : english,
                Owner = this
            });

            index++;
        }
    }

    /// <summary>Der Eintrag gilt als gewählt, sobald mindestens eine Option gewählt ist.</summary>
    public void RefreshSelectionState()
    {
        if (HasOptions)
        {
            IsSelected = Options.Any(x => x.IsSelected);
        }
    }
}
