using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Uebergang zwischen den Eingabefeldern und <see cref="ContactFields"/>,
/// samt Herkunft der Werte und offenen Konflikten.
/// </summary>
/// <remarks>
/// Ob ein erkannter Wert ein Feld fuellt, entscheidet allein
/// <see cref="ContactFieldMerger"/>. Die Quellen waehlen nur die Betriebsart:
/// Der Code fuellt Leeres und fragt bei Abweichungen, die Rueckseite fuellt
/// nur Leeres, die Auswertung der Vorderseite ersetzt hoechstens ihr eigenes,
/// unveraendertes Ergebnis und fragt beim Rest.
/// </remarks>
public partial class LeadWizardViewModel
{
    /// <summary>
    /// Wahr, waehrend erkannte Werte in die Felder geschrieben werden. Dann
    /// ist eine Feldaenderung keine Eingabe des Benutzers.
    /// </summary>
    private bool _writingRecognizedValues;

    private ContactFieldSources _fieldSources = ContactFieldSources.Empty;

    /// <summary>Beschriftung der Herkunft je Feld, fuer die Marke neben dem Feldnamen.</summary>
    [ObservableProperty]
    private FieldSourceLabels fieldSourceLabels = FieldSourceLabels.None;

    /// <summary>Offene Konflikte bei Name, Firma und Kontaktwegen.</summary>
    public ObservableCollection<ContactConflictItem> ContactConflicts { get; } = [];

    /// <summary>Offene Konflikte bei der Anschrift.</summary>
    public ObservableCollection<ContactConflictItem> AddressConflicts { get; } = [];

    public bool HasContactConflicts => ContactConflicts.Count > 0;

    public bool HasAddressConflicts => AddressConflicts.Count > 0;

    private ContactFields ReadContactFields() => new()
    {
        FirstName = FirstName,
        LastName = LastName,
        Company = Company,
        JobTitle = JobTitle,
        Email = Email,
        Phone = Phone,
        Mobile = Mobile,
        Website = Website,
        Street = Street,
        ZipCode = ZipCode,
        City = City,
        Country = Country
    };

    private void WriteContactFields(ContactFields fields)
    {
        FirstName = fields.FirstName;
        LastName = fields.LastName;
        Company = fields.Company;
        JobTitle = fields.JobTitle;
        Email = fields.Email;
        Phone = fields.Phone;
        Mobile = fields.Mobile;
        Website = fields.Website;
        Street = fields.Street;
        ZipCode = fields.ZipCode;
        City = fields.City;
        Country = fields.Country;
    }

    /// <summary>
    /// Uebernimmt erkannte Werte und liefert, wie viele Felder sich geaendert haben.
    /// </summary>
    /// <remarks>
    /// Werte, die der Merger nicht uebernimmt, weil schon etwas anderes
    /// dasteht, landen als Konflikt vor dem Benutzer. Bis er entscheidet,
    /// bleibt der alte Wert stehen.
    /// </remarks>
    private int MergeContactFields(
        ContactFields incoming,
        ContactMergeMode mode,
        ContactFieldSource source,
        IDictionary<string, string>? analysisValues = null)
    {
        var result = ContactFieldMerger.Merge(
            ReadContactFields(),
            incoming,
            mode,
            analysisValues,
            CurrentPlaceholders(),
            source);

        WriteRecognizedFields(result.Fields);

        foreach (var field in result.Taken)
        {
            SetFieldSource(field, source);
        }

        foreach (var conflict in result.Conflicts)
        {
            AddConflict(conflict);
        }

        return result.Changed;
    }

    /// <summary>
    /// Felder, die nur vorbelegt sind. Heute nur das Land, solange niemand es
    /// angefasst hat.
    /// </summary>
    private IReadOnlySet<string> CurrentPlaceholders()
    {
        var placeholders = new HashSet<string>();

        if (_fieldSources.Get(nameof(ContactFields.Country)) == ContactFieldSource.None &&
            string.Equals(Country?.Trim(), DefaultCountry, StringComparison.OrdinalIgnoreCase))
        {
            placeholders.Add(nameof(ContactFields.Country));
        }

        return placeholders;
    }

    private void WriteRecognizedFields(ContactFields fields)
    {
        _writingRecognizedValues = true;

        try
        {
            WriteContactFields(fields);
        }
        finally
        {
            _writingRecognizedValues = false;
        }
    }

    private void SetFieldSource(string field, ContactFieldSource source)
    {
        var updated = _fieldSources.With(field, source);

        if (ReferenceEquals(updated, _fieldSources))
        {
            return;
        }

        _fieldSources = updated;
        FieldSourceLabels = new FieldSourceLabels(_fieldSources);
    }

    /// <summary>Herkunft aus dem gespeicherten Lead, beim Oeffnen.</summary>
    private void LoadFieldSources(LocalLead lead)
    {
        _fieldSources = ContactFieldSources.Parse(lead.FieldSourcesJson);
        FieldSourceLabels = new FieldSourceLabels(_fieldSources);
        ContactConflicts.Clear();
        AddressConflicts.Clear();
        RaiseConflictStateChanged();
    }

    /// <summary>
    /// Eine Feldaenderung, die nicht aus der Erkennung kommt, ist eine
    /// Eingabe. Ein offener Konflikt am selben Feld ist damit beantwortet.
    /// </summary>
    private void TrackManualFieldEdit(string? propertyName)
    {
        if (_writingRecognizedValues ||
            _loadingLead ||
            Lead is null ||
            propertyName is null ||
            !ContactFields.Names.Contains(propertyName))
        {
            return;
        }

        var value = ReadContactFields().Get(propertyName);

        SetFieldSource(
            propertyName,
            string.IsNullOrWhiteSpace(value) ? ContactFieldSource.None : ContactFieldSource.Manual);

        RemoveConflict(propertyName);
    }

    private void AddConflict(ContactFieldConflict conflict)
    {
        RemoveConflict(conflict.Field);

        var fieldLabel = Texts.Get(LeadRequiredFields.LabelKeyFor(conflict.Field));
        var item = new ContactConflictItem(
            conflict,
            fieldLabel,
            Texts.Format("Conflict_IncomingFormat", Texts.Get(FieldSourceLabels.LabelKeyFor(conflict.IncomingSource))),
            Texts.Format("Conflict_KeepA11yFormat", fieldLabel, conflict.Current),
            Texts.Format("Conflict_TakeA11yFormat", fieldLabel, conflict.Incoming));

        TargetConflictList(conflict.Field).Add(item);
        RaiseConflictStateChanged();
    }

    private void RemoveConflict(string field)
    {
        var list = TargetConflictList(field);
        var existing = list.FirstOrDefault(x => x.Field == field);

        if (existing is null)
        {
            return;
        }

        list.Remove(existing);
        RaiseConflictStateChanged();
    }

    private ObservableCollection<ContactConflictItem> TargetConflictList(string field) =>
        LeadRequiredFields.StepFor(field) == LeadWizardStepKind.Address
            ? AddressConflicts
            : ContactConflicts;

    private void RaiseConflictStateChanged()
    {
        OnPropertyChanged(nameof(HasContactConflicts));
        OnPropertyChanged(nameof(HasAddressConflicts));
    }

    /// <summary>Der neue Wert gewinnt.</summary>
    [RelayCommand]
    private async Task TakeIncomingValueAsync(ContactConflictItem? item)
    {
        if (item is null)
        {
            return;
        }

        ApplyIncoming(item);
        await SaveAsync();
    }

    /// <summary>Der eingetragene Wert bleibt.</summary>
    [RelayCommand]
    private void KeepCurrentValue(ContactConflictItem? item)
    {
        if (item is not null)
        {
            RemoveConflict(item.Field);
        }
    }

    [RelayCommand]
    private async Task TakeAllIncomingValuesAsync(string? section)
    {
        var list = section == nameof(LeadWizardStepKind.Address) ? AddressConflicts : ContactConflicts;

        foreach (var item in list.ToArray())
        {
            ApplyIncoming(item);
        }

        await SaveAsync();
    }

    [RelayCommand]
    private void KeepAllCurrentValues(string? section)
    {
        var list = section == nameof(LeadWizardStepKind.Address) ? AddressConflicts : ContactConflicts;
        list.Clear();
        RaiseConflictStateChanged();
    }

    private void ApplyIncoming(ContactConflictItem item)
    {
        WriteRecognizedFields(ReadContactFields().With(item.Field, item.Incoming));
        SetFieldSource(item.Field, item.IncomingSource);

        // So darf eine spaetere Auswertung den Wert weiter verbessern, solange
        // ihn niemand anfasst - wie bei jedem anderen Wert, den sie eintrug.
        if (item.IncomingSource == ContactFieldSource.CardText)
        {
            _analysisValues[item.Field] = item.Incoming;
        }

        RemoveConflict(item.Field);
    }
}

/// <summary>
/// Ein offener Konflikt, aufbereitet fuer die Anzeige.
/// </summary>
public sealed class ContactConflictItem(
    ContactFieldConflict conflict,
    string fieldLabel,
    string incomingCaption,
    string keepDescription,
    string takeDescription)
{
    public string Field => conflict.Field;

    public string Current => conflict.Current;

    public string Incoming => conflict.Incoming;

    public ContactFieldSource IncomingSource => conflict.IncomingSource;

    public string FieldLabel => fieldLabel;

    /// <summary>Ueberschrift der Kachel mit dem neuen Wert, etwa "Neu · aus Code".</summary>
    public string IncomingCaption => incomingCaption;

    /// <summary>Was ein Bildschirmleser zu den beiden Kacheln vorliest.</summary>
    public string KeepDescription => keepDescription;

    public string TakeDescription => takeDescription;
}

/// <summary>
/// Herkunft je Feld als Text, ueber einen Indexer bindbar:
/// <c>{Binding FieldSourceLabels[FirstName]}</c>.
/// </summary>
/// <remarks>
/// Unveraenderlich. Aendert sich eine Herkunft, ersetzt das ViewModel die
/// ganze Instanz; so aktualisieren sich alle Marken ueber eine einzige
/// Aenderungsmeldung.
///
/// "Von Hand" erscheint nur, wenn an diesem Lead ueberhaupt etwas erkannt
/// wurde. Bei einem ganz getippten Lead staende es sonst an jedem Feld und
/// sagte nichts.
/// </remarks>
public sealed class FieldSourceLabels
{
    public static FieldSourceLabels None { get; } = new(ContactFieldSources.Empty);

    private readonly ContactFieldSources _sources;

    public FieldSourceLabels(ContactFieldSources sources)
    {
        _sources = sources;
    }

    public string this[string field]
    {
        get
        {
            var source = _sources.Get(field);

            if (source == ContactFieldSource.None ||
                source == ContactFieldSource.Manual && !_sources.HasRecognizedField)
            {
                return "";
            }

            return Localization.LocalizationService.Current.Get(LabelKeyFor(source));
        }
    }

    public static string LabelKeyFor(ContactFieldSource source) => source switch
    {
        ContactFieldSource.Code => "FieldSource_Code",
        ContactFieldSource.CardText => "FieldSource_CardText",
        ContactFieldSource.BackText => "FieldSource_BackText",
        _ => "FieldSource_Manual"
    };
}
