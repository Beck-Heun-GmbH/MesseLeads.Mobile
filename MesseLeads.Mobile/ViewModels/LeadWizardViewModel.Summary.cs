using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Die Zusammenfassung vor dem Speichern.
/// </summary>
public partial class LeadWizardViewModel
{
    [ObservableProperty]
    private IReadOnlyList<LeadSummarySection> summarySections = [];

    [ObservableProperty]
    private string summaryInitials = "";

    [ObservableProperty]
    private string summaryHeadline = "";

    [ObservableProperty]
    private string? summarySubline;

    [ObservableProperty]
    private string? summaryFrontImagePath;

    [ObservableProperty]
    private string? summaryBackImagePath;

    public bool HasSummarySubline => !string.IsNullOrWhiteSpace(SummarySubline);

    public bool HasSummaryImages =>
        !string.IsNullOrWhiteSpace(SummaryFrontImagePath) ||
        !string.IsNullOrWhiteSpace(SummaryBackImagePath);

    public bool HasSummaryFrontImage => !string.IsNullOrWhiteSpace(SummaryFrontImagePath);

    public bool HasSummaryBackImage => !string.IsNullOrWhiteSpace(SummaryBackImagePath);

    partial void OnSummarySublineChanged(string? value) => OnPropertyChanged(nameof(HasSummarySubline));

    partial void OnSummaryFrontImagePathChanged(string? value)
    {
        OnPropertyChanged(nameof(HasSummaryImages));
        OnPropertyChanged(nameof(HasSummaryFrontImage));
    }

    partial void OnSummaryBackImagePathChanged(string? value)
    {
        OnPropertyChanged(nameof(HasSummaryImages));
        OnPropertyChanged(nameof(HasSummaryBackImage));
    }

    /// <summary>
    /// Stellt zusammen, was die Zusammenfassung zeigt.
    /// </summary>
    /// <remarks>
    /// Die Seite zeigte frueher nur Name, Firma, E-Mail und Telefon. Wer vor
    /// dem Speichern pruefen wollte, was er im Auswahlbereich angekreuzt hatte,
    /// musste zurueckblaettern. Jetzt steht alles da, je Abschnitt mit einem
    /// Sprung zum passenden Schritt.
    /// </remarks>
    private async Task BuildSummaryAsync()
    {
        var name = string.Join(" ", new[] { Salutation, FirstName, LastName }
            .Where(x => !string.IsNullOrWhiteSpace(x))).Trim();

        SummaryHeadline = !string.IsNullOrWhiteSpace($"{FirstName}{LastName}")
            ? name
            : !string.IsNullOrWhiteSpace(Company) ? Company! : Texts.Get("Lead_Unnamed");

        SummarySubline = string.IsNullOrWhiteSpace($"{FirstName}{LastName}")
            ? JobTitle
            : string.Join(" · ", new[] { JobTitle, Company }.Where(x => !string.IsNullOrWhiteSpace(x)));

        SummaryInitials = BuildInitials(SummaryHeadline);

        var sections = new List<LeadSummarySection>();
        var contactIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.Contact);
        var addressIndex = _steps.FindIndex(x => x.Kind == LeadWizardStepKind.Address);

        if (contactIndex >= 0)
        {
            sections.Add(CreateSection(
                Texts.Get("Summary_SectionContact"),
                contactIndex,
                FieldRow(nameof(LocalLead.Company), Company),
                FieldRow(nameof(LocalLead.JobTitle), JobTitle),
                FieldRow(nameof(LocalLead.Email), Email),
                FieldRow(nameof(LocalLead.Phone), Phone),
                FieldRow(nameof(LocalLead.Mobile), Mobile),
                FieldRow(nameof(LocalLead.Website), Website)));
        }

        if (addressIndex >= 0)
        {
            var cityLine = string.Join(" ", new[] { ZipCode, City }
                .Where(x => !string.IsNullOrWhiteSpace(x)));

            sections.Add(CreateSection(
                Texts.Get("Summary_SectionAddress"),
                addressIndex,
                FieldRow(nameof(LocalLead.Street), Street),
                string.IsNullOrWhiteSpace(cityLine)
                    ? null
                    : new LeadSummaryRow(Texts.Get("Summary_CityLine"), cityLine),
                FieldRow(nameof(LocalLead.Country), Country)));
        }

        for (var index = 0; index < _steps.Count; index++)
        {
            var step = _steps[index];

            if (step.Kind != LeadWizardStepKind.LookupGroup || step.GroupKey is null)
            {
                continue;
            }

            var rows = new List<LeadSummaryRow?>();

            if (_itemsByGroup.TryGetValue(step.GroupKey, out var items))
            {
                rows.AddRange(items.Where(x => x.HasValue).Select(SelectionRow));
            }

            if (step.GroupKey == FollowUpGroupKey)
            {
                if (FollowUpAppointmentStart is { } start && FollowUpAppointmentEnd is { } end)
                {
                    rows.Add(new LeadSummaryRow(
                        Texts.Get("Summary_FollowUpAppointment"),
                        Texts.Format("Summary_AppointmentValueFormat", start, end)));
                }

                if (!string.IsNullOrWhiteSpace(FollowUpNotes))
                {
                    rows.Add(new LeadSummaryRow(Texts.Get("Lookup_FollowUpNote"), FollowUpNotes.Trim()));
                }
            }

            sections.Add(CreateSection(step.Title, index, [.. rows]));
        }

        SummarySections = sections;

        await LoadSummaryImagesAsync();
    }

    private LeadSummarySection CreateSection(string title, int stepIndex, params LeadSummaryRow?[] rows) => new()
    {
        Title = title,
        StepIndex = stepIndex,
        Rows = rows.OfType<LeadSummaryRow>().ToList(),
        EmptyText = Texts.Get("Summary_Empty"),
        EditText = Texts.Get("Summary_Edit")
    };

    private static LeadSummaryRow? FieldRow(string field, string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : new LeadSummaryRow(Texts.Get(LeadRequiredFields.LabelKeyFor(field)), value.Trim());

    private static LeadSummaryRow SelectionRow(SelectableLookupItem item)
    {
        string? detail = null;

        if (item.ShowText)
        {
            detail = item.TextValue?.Trim();
        }
        else if (item.ShowEitherOr)
        {
            detail = item.OptionAChosen ? item.DisplayOptionA
                : item.OptionBChosen ? item.DisplayOptionB
                : item.SelectedOption;
        }
        else if (item.ShowOptions)
        {
            detail = string.Join(", ", item.Options.Where(x => x.IsSelected).Select(x => x.DisplayValue));
        }

        return string.IsNullOrWhiteSpace(detail)
            ? new LeadSummaryRow("", "✓  " + item.DisplayLabel)
            : new LeadSummaryRow(item.DisplayLabel, detail);
    }

    private static string BuildInitials(string text)
    {
        var letters = text
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => char.IsLetter(x[0]))
            .Select(x => char.ToUpperInvariant(x[0]))
            .ToList();

        return letters.Count switch
        {
            0 => "?",
            1 => letters[0].ToString(),
            _ => $"{letters[0]}{letters[^1]}"
        };
    }

    private async Task LoadSummaryImagesAsync()
    {
        if (Lead is null)
        {
            SummaryFrontImagePath = null;
            SummaryBackImagePath = null;
            return;
        }

        try
        {
            var front = await _imageService.GetLatestBusinessCardImageAsync(Lead.LocalId);
            var back = await _imageService.GetLatestBusinessCardImageAsync(
                Lead.LocalId,
                LocalLeadImageService.BusinessCardBackImageType);

            SummaryFrontImagePath = ExistingPath(front?.LocalFilePath);
            SummaryBackImagePath = ExistingPath(back?.LocalFilePath);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Fotos fuer die Zusammenfassung nicht ladbar: " + ex);
            SummaryFrontImagePath = null;
            SummaryBackImagePath = null;
        }
    }

    private static string? ExistingPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? path : null;

    /// <summary>
    /// Springt aus der Zusammenfassung zum Schritt eines Abschnitts.
    /// </summary>
    [RelayCommand]
    private async Task EditSummarySectionAsync(LeadSummarySection? section)
    {
        if (section is null || section.StepIndex < 0 || section.StepIndex >= _steps.Count)
        {
            return;
        }

        await SaveAsync();
        ClearRequiredFieldsNotice();
        ResetCaptureToBusinessCardFront();
        StepIndex = section.StepIndex;
        UpdateStep();
        await EnsureCurrentStepDataLoadedAsync();
    }
}
