using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Anrede: drei Felder zum Antippen und ein Vorschlag aus dem Vornamen.
/// </summary>
/// <remarks>
/// Der Vorschlag greift nur, solange die Anrede leer ist oder selbst ein
/// Vorschlag war. Was der Benutzer angetippt hat, bleibt - auch wenn er den
/// Vornamen danach noch aendert. Beim Laden eines gespeicherten Leads wird
/// nichts vorgeschlagen, damit sich ein Lead nicht still veraendert, nur
/// weil er geoeffnet wurde.
/// </remarks>
public partial class LeadWizardViewModel
{
    private bool _applyingSalutationSuggestion;
    private bool _loadingLead;

    /// <summary>Die aktuelle Anrede stammt aus dem Vornamen, nicht vom Benutzer.</summary>
    [ObservableProperty]
    private bool isSalutationSuggested;

    public bool IsSalutationMale => Salutation == Salutations.Male;

    public bool IsSalutationFemale => Salutation == Salutations.Female;

    public bool IsSalutationDiverse => Salutation == Salutations.Diverse;

    public bool IsSalutationHighlighted =>
        HighlightedFields.Contains(nameof(LocalLead.Gender), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Antippen waehlt die Anrede; erneutes Antippen derselben nimmt sie
    /// wieder zurueck.
    /// </summary>
    [RelayCommand]
    private void SelectSalutation(string? option)
    {
        Salutation = string.Equals(Salutation, option, StringComparison.Ordinal) ? null : option;
    }

    partial void OnSalutationChanged(string? value)
    {
        if (!_applyingSalutationSuggestion)
        {
            IsSalutationSuggested = false;
        }

        OnPropertyChanged(nameof(IsSalutationMale));
        OnPropertyChanged(nameof(IsSalutationFemale));
        OnPropertyChanged(nameof(IsSalutationDiverse));
    }

    partial void OnFirstNameChanged(string? value)
    {
        if (_loadingLead ||
            (!string.IsNullOrWhiteSpace(Salutation) && !IsSalutationSuggested))
        {
            return;
        }

        var guess = SalutationGuesser.Guess(value);

        _applyingSalutationSuggestion = true;

        try
        {
            // Ohne Treffer faellt auch ein frueherer Vorschlag weg: Er passte
            // zu einem Vornamen, der so nicht mehr dasteht.
            Salutation = guess;
            IsSalutationSuggested = guess is not null;
        }
        finally
        {
            _applyingSalutationSuggestion = false;
        }
    }
}
