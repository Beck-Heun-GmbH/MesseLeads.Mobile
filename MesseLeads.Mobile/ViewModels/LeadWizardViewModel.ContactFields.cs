using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.ViewModels;

/// <summary>
/// Uebergang zwischen den Eingabefeldern und <see cref="ContactFields"/>.
/// </summary>
/// <remarks>
/// Ob ein erkannter Wert ein Feld fuellt, entscheidet allein
/// <see cref="ContactFieldMerger"/>. Die Quellen waehlen nur die Betriebsart:
/// QR-Code ersetzt, die Rueckseite fuellt nur Leeres, die Auswertung der
/// Vorderseite ersetzt hoechstens ihr eigenes, unveraendertes Ergebnis.
/// </remarks>
public partial class LeadWizardViewModel
{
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
    private int MergeContactFields(
        ContactFields incoming,
        ContactMergeMode mode,
        IDictionary<string, string>? analysisValues = null)
    {
        var result = ContactFieldMerger.Merge(ReadContactFields(), incoming, mode, analysisValues);
        WriteContactFields(result.Fields);
        return result.Changed;
    }
}
