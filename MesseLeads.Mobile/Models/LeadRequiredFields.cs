using System.Text.Json;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

public sealed class LeadRequiredFields(IEnumerable<string> keys)
{
    private sealed record Field(string LabelKey, LeadWizardStepKind Step, Func<LocalLead, string?> Read);

    private static readonly Dictionary<string, Field> Fields = new(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(LocalLead.Gender)] = new("Contact_Salutation", LeadWizardStepKind.Contact, lead => lead.Gender),
        [nameof(LocalLead.FirstName)] = new("Contact_FirstName", LeadWizardStepKind.Contact, lead => lead.FirstName),
        [nameof(LocalLead.LastName)] = new("Contact_LastName", LeadWizardStepKind.Contact, lead => lead.LastName),
        [nameof(LocalLead.Company)] = new("Contact_Company", LeadWizardStepKind.Contact, lead => lead.Company),
        [nameof(LocalLead.JobTitle)] = new("Contact_JobTitle", LeadWizardStepKind.Contact, lead => lead.JobTitle),
        [nameof(LocalLead.Email)] = new("Contact_Email", LeadWizardStepKind.Contact, lead => lead.Email),
        [nameof(LocalLead.Phone)] = new("Contact_Phone", LeadWizardStepKind.Contact, lead => lead.Phone),
        [nameof(LocalLead.Mobile)] = new("Contact_Mobile", LeadWizardStepKind.Contact, lead => lead.Mobile),
        [nameof(LocalLead.Website)] = new("Contact_Website", LeadWizardStepKind.Contact, lead => lead.Website),
        [nameof(LocalLead.Street)] = new("Contact_Street", LeadWizardStepKind.Address, lead => lead.Street),
        [nameof(LocalLead.ZipCode)] = new("Contact_PostalCode", LeadWizardStepKind.Address, lead => lead.ZipCode),
        [nameof(LocalLead.City)] = new("Contact_City", LeadWizardStepKind.Address, lead => lead.City),
        [nameof(LocalLead.Country)] = new("Contact_Country", LeadWizardStepKind.Address, lead => lead.Country)
    };

    /// <summary>
    /// Felder, die die App nicht mehr erfasst.
    /// </summary>
    /// <remarks>
    /// Ein unbekannter Pflichtschluessel gilt sonst als fehlend, und ein Lead
    /// liesse sich weder abschliessen noch hochladen. "Notes" gibt es in der
    /// App nicht mehr; fuehrt der Server es noch als Pflichtfeld (etwa fuer
    /// die Erfassung im Portal), betrifft das die App nicht.
    /// </remarks>
    private static readonly HashSet<string> RetiredKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Notes"
    };

    private readonly HashSet<string> _keys = new(
        keys.Where(key => !RetiredKeys.Contains(key)),
        StringComparer.OrdinalIgnoreCase);

    public static LeadRequiredFields? Parse(string? json) =>
        json is not null && JsonSerializer.Deserialize<string[]>(json) is { } fieldKeys &&
        Array.TrueForAll(fieldKeys, key => !string.IsNullOrWhiteSpace(key))
            ? new LeadRequiredFields(fieldKeys)
            : null;

    public bool Contains(string key) => _keys.Contains(key);

    public static string LabelKeyFor(string key) => Fields.GetValueOrDefault(key)?.LabelKey ?? key;

    public static LeadWizardStepKind? StepFor(string key) => Fields.GetValueOrDefault(key)?.Step;

    public IReadOnlyList<string> FindMissing(LocalLead lead, LeadWizardStepKind? step = null) =>
        _keys.Where(key => Fields.TryGetValue(key, out var field)
            ? (step is null || field.Step == step) && string.IsNullOrWhiteSpace(field.Read(lead))
            : step is null).ToArray();

    public static string FormatMissing(AppLanguage language, IReadOnlyList<string> missing) =>
        AppTexts.Format(language, "Wizard_MissingRequiredFieldsFormat",
            string.Join(", ", missing.Select(key => AppTexts.Get(language, LabelKeyFor(key)))));
}
