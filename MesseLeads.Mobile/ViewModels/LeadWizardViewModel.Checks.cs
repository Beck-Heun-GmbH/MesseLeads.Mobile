using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Hinweise im Kontakt- und Adressschritt: Formatpruefung und Dubletten.
/// </summary>
/// <remarks>
/// Beides warnt nur und haelt niemanden auf. Am Stand ist ein Lead mit einer
/// zweifelhaften Nummer besser als gar keiner, und ob ein Treffer wirklich
/// dieselbe Person ist, weiss nur der Benutzer.
/// </remarks>
public partial class LeadWizardViewModel
{
    private static readonly string[] FormatCheckedFields =
    [
        nameof(LocalLead.Email),
        nameof(LocalLead.Phone),
        nameof(LocalLead.Mobile),
        nameof(LocalLead.ZipCode)
    ];

    /// <summary>
    /// Felder, deren Form beanstandet werden darf.
    /// </summary>
    /// <remarks>
    /// Waehrend des Tippens ist eine halbe E-Mail-Adresse kein Fehler. Ein Feld
    /// wird erst beanstandet, wenn der Benutzer es verlassen hat - oder wenn es
    /// beim Betreten des Schritts schon gefuellt war, etwa von der
    /// Texterkennung. Dann ist der Wert fertig und ein Lesefehler soll sofort
    /// auffallen.
    /// </remarks>
    private readonly HashSet<string> _formatTouched = new(StringComparer.OrdinalIgnoreCase);

    private List<LocalLead>? _duplicateCandidates;
    private readonly HashSet<Guid> _dismissedDuplicates = [];
    private LeadDuplicateMatch? _duplicateMatch;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HighlightedFields))]
    private IReadOnlyList<string> invalidFormatFields = [];

    /// <summary>
    /// Felder mit rotem Rahmen: leere Pflichtfelder und Felder mit falscher Form.
    /// </summary>
    public IReadOnlyList<string> HighlightedFields =>
        MissingRequiredFields.Concat(InvalidFormatFields).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEmailFormatError))]
    private string? emailFormatError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoneFormatError))]
    private string? phoneFormatError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMobileFormatError))]
    private string? mobileFormatError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasZipCodeFormatError))]
    private string? zipCodeFormatError;

    public bool HasEmailFormatError => EmailFormatError is not null;
    public bool HasPhoneFormatError => PhoneFormatError is not null;
    public bool HasMobileFormatError => MobileFormatError is not null;
    public bool HasZipCodeFormatError => ZipCodeFormatError is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDuplicateHint))]
    private string? duplicateHintText;

    public bool ShowDuplicateHint => DuplicateHintText is not null;

    /// <summary>
    /// Vom Formular gerufen, wenn ein Feld den Fokus verliert.
    /// </summary>
    public void MarkFieldTouched(string field)
    {
        if (_formatTouched.Add(field))
        {
            RefreshFormatErrors();
        }
    }

    /// <summary>
    /// Wird beim Betreten des Kontakt- oder Adressschritts gerufen.
    /// </summary>
    private async Task PrepareFieldChecksAsync()
    {
        if (Lead is { } lead)
        {
            ApplyEditsToLead(lead);
        }

        foreach (var field in FormatCheckedFields)
        {
            if (!string.IsNullOrWhiteSpace(ReadField(field)))
            {
                _formatTouched.Add(field);
            }
        }

        RefreshFormatErrors();

        try
        {
            _duplicateCandidates ??= await _localLeadService.GetAllAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Dublettenpruefung nicht moeglich: " + ex);
            _duplicateCandidates = [];
        }

        RefreshDuplicate();
    }

    /// <summary>Aus <see cref="OnPropertyChanged"/> bei jeder Aenderung.</summary>
    private void UpdateFieldChecks(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(Email):
                RefreshFormatErrors();
                RefreshDuplicate();
                break;
            case nameof(Phone):
            case nameof(Mobile):
            case nameof(ZipCode):
            case nameof(Country):
                RefreshFormatErrors();
                break;
            case nameof(FirstName):
            case nameof(LastName):
            case nameof(Company):
                RefreshDuplicate();
                break;
            case nameof(MissingRequiredFields):
                OnPropertyChanged(nameof(HighlightedFields));
                break;
        }
    }

    private string? ReadField(string field) => field switch
    {
        nameof(LocalLead.Email) => Email,
        nameof(LocalLead.Phone) => Phone,
        nameof(LocalLead.Mobile) => Mobile,
        nameof(LocalLead.ZipCode) => ZipCode,
        _ => null
    };

    private void RefreshFormatErrors()
    {
        EmailFormatError = Check(nameof(LocalLead.Email), LeadFieldFormat.IsValidEmail(Email), "Check_EmailFormat");
        PhoneFormatError = Check(nameof(LocalLead.Phone), LeadFieldFormat.IsValidPhone(Phone), "Check_PhoneFormat");
        MobileFormatError = Check(nameof(LocalLead.Mobile), LeadFieldFormat.IsValidPhone(Mobile), "Check_PhoneFormat");
        ZipCodeFormatError = Check(nameof(LocalLead.ZipCode), LeadFieldFormat.IsValidZipCode(ZipCode, Country), "Check_ZipCodeFormat");

        var invalid = new List<string>();
        if (EmailFormatError is not null) invalid.Add(nameof(LocalLead.Email));
        if (PhoneFormatError is not null) invalid.Add(nameof(LocalLead.Phone));
        if (MobileFormatError is not null) invalid.Add(nameof(LocalLead.Mobile));
        if (ZipCodeFormatError is not null) invalid.Add(nameof(LocalLead.ZipCode));

        if (!invalid.SequenceEqual(InvalidFormatFields))
        {
            InvalidFormatFields = invalid;
        }
    }

    private string? Check(string field, bool valid, string textKey) =>
        valid || !_formatTouched.Contains(field) ? null : Texts.Get(textKey);

    private void RefreshDuplicate()
    {
        if (_duplicateCandidates is null || Lead is null)
        {
            return;
        }

        var match = LeadDuplicateMatcher.Find(
            Lead.LocalId,
            Email,
            FirstName,
            LastName,
            Company,
            _duplicateCandidates.Where(x => !_dismissedDuplicates.Contains(x.LocalId)));

        _duplicateMatch = match;
        DuplicateHintText = match is null ? null : DescribeDuplicate(match);
    }

    private static string DescribeDuplicate(LeadDuplicateMatch match)
    {
        var lead = match.Lead;
        var name = $"{lead.FirstName} {lead.LastName}".Trim();
        var who = string.Join(" · ", new[] { name, lead.Company }.Where(x => !string.IsNullOrWhiteSpace(x)));

        if (string.IsNullOrWhiteSpace(who))
        {
            who = lead.Email ?? Texts.Get("Lead_Unnamed");
        }

        return Texts.Format(
            match.Reason == LeadDuplicateReason.Email
                ? "Check_DuplicateEmailFormat"
                : "Check_DuplicateNameFormat",
            who,
            lead.CreatedUtc.ToLocalTime());
    }

    /// <summary>
    /// Den gefundenen Lead weiterbearbeiten statt einen zweiten anzulegen.
    /// </summary>
    /// <remarks>
    /// Ein frischer Entwurf wird dabei verworfen - sonst laege er als
    /// halbfertige Dublette in den Entwuerfen. Ein Lead, der schon gesendet
    /// war, wird nur gespeichert.
    /// </remarks>
    [RelayCommand]
    private async Task OpenDuplicateAsync()
    {
        if (_duplicateMatch is not { } match || Lead is not { } current)
        {
            return;
        }

        var discardCurrent = current.SyncStatus == "Draft" && current.ServerId is null;

        var confirmed = await Shell.Current.DisplayAlertAsync(
            Texts.Get("Check_DuplicateOpenTitle"),
            Texts.Get(discardCurrent ? "Check_DuplicateOpenDiscards" : "Check_DuplicateOpenKeeps"),
            Texts.Get("Common_Open"),
            Texts.Get("Common_Cancel"));

        if (!confirmed)
        {
            return;
        }

        if (discardCurrent)
        {
            IsFinishing = true;
            await _localLeadService.DeleteAsync(current);
        }
        else
        {
            await SaveAsync();
        }

        await _navigationService.ReplaceLeadWizardAsync(match.Lead.LocalId);
    }

    /// <summary>
    /// Der Treffer ist eine andere Person; fuer diesen Lead nicht mehr fragen.
    /// </summary>
    [RelayCommand]
    private void IgnoreDuplicate()
    {
        if (_duplicateMatch is { } match)
        {
            _dismissedDuplicates.Add(match.Lead.LocalId);
        }

        RefreshDuplicate();
    }
}
