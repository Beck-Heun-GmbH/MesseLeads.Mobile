using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MesseLeads.Mobile.Models;

public partial class SelectableLookupItem : ObservableObject
{
    public string Group { get; set; } = "";

    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>0 = Mehrfachauswahl, 1 = Entweder-oder, 2 = Textfeld.</summary>
    public int FieldType { get; set; }

    public string? OptionA { get; set; }

    public string? OptionB { get; set; }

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

    /// <summary>Übernimmt die Optionen des Stammdatensatzes.</summary>
    public void SetOptions(IEnumerable<string> options)
    {
        Options.Clear();

        foreach (var option in options)
        {
            Options.Add(new SelectableLookupOption { Value = option, Owner = this });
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
