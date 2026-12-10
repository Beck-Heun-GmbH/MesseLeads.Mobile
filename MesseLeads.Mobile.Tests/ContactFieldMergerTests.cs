using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Haelt fest, wie erkannte Werte in die Felder kommen - so, wie es vor dem
/// Zusammenfuehren an den einzelnen Stellen im Wizard geregelt war.
/// </summary>
public sealed class ContactFieldMergerTests
{
    private static readonly ContactFields Filled = new()
    {
        FirstName = "Vorname",
        LastName = "Nachname",
        Company = "Beispiel GmbH",
        Email = "kontakt@example.com",
        Country = "Deutschland"
    };

    // ---- QR-Code: jeder gefundene Wert ersetzt ----

    [Fact]
    public void Overwrite_ErsetztGefundeneWerte_BehaeltDenRest()
    {
        var incoming = new ContactFields { Company = "Neue AG", Phone = "+49 30 123456" };

        var result = ContactFieldMerger.Merge(Filled, incoming, ContactMergeMode.Overwrite);

        Assert.Equal("Neue AG", result.Fields.Company);
        Assert.Equal("+49 30 123456", result.Fields.Phone);
        Assert.Equal("Vorname", result.Fields.FirstName);
        Assert.Equal("kontakt@example.com", result.Fields.Email);
        Assert.Equal(2, result.Changed);
    }

    [Fact]
    public void Overwrite_LeererWert_UeberschreibtNichts()
    {
        var incoming = new ContactFields { FirstName = "  ", Email = "" };

        var result = ContactFieldMerger.Merge(Filled, incoming, ContactMergeMode.Overwrite);

        Assert.Equal(Filled, result.Fields);
        Assert.Equal(0, result.Changed);
    }

    [Fact]
    public void Overwrite_ErsetztAuchDasVorbelegteLand()
    {
        var result = ContactFieldMerger.Merge(Filled, new ContactFields { Country = "Österreich" }, ContactMergeMode.Overwrite);

        Assert.Equal("Österreich", result.Fields.Country);
    }

    // ---- Rueckseite: nur leere Felder ----

    [Fact]
    public void FillEmpty_FuelltNurLeereFelder_UndZaehltSie()
    {
        var incoming = new ContactFields
        {
            FirstName = "Anders",
            Phone = "+49 30 123456",
            City = "Berlin",
            Country = "Schweiz"
        };

        var result = ContactFieldMerger.Merge(Filled, incoming, ContactMergeMode.FillEmpty);

        Assert.Equal("Vorname", result.Fields.FirstName);
        Assert.Equal("Deutschland", result.Fields.Country);
        Assert.Equal("+49 30 123456", result.Fields.Phone);
        Assert.Equal("Berlin", result.Fields.City);
        Assert.Equal(2, result.Changed);
    }

    [Fact]
    public void FillEmpty_FeldAusLeerzeichen_GiltAlsLeer()
    {
        var current = Filled with { JobTitle = "   " };

        var result = ContactFieldMerger.Merge(current, new ContactFields { JobTitle = "Einkauf" }, ContactMergeMode.FillEmpty);

        Assert.Equal("Einkauf", result.Fields.JobTitle);
        Assert.Equal(1, result.Changed);
    }

    // ---- Vorderseite: Auswertung mit Herkunft ----

    [Fact]
    public void Analysis_FuelltLeereFelder_UndMerktSichDieWerte()
    {
        var memory = new Dictionary<string, string>();

        var result = ContactFieldMerger.Merge(
            new ContactFields { Country = "Deutschland" },
            new ContactFields { FirstName = "Vorname", Email = "kontakt@example.com" },
            ContactMergeMode.Analysis,
            memory);

        Assert.Equal("Vorname", result.Fields.FirstName);
        Assert.Equal("Vorname", memory["FirstName"]);
        Assert.Equal("kontakt@example.com", memory["Email"]);
    }

    [Fact]
    public void Analysis_ZweiterLauf_ErsetztEigenesUnveraendertesErgebnis()
    {
        var memory = new Dictionary<string, string>();
        var first = ContactFieldMerger.Merge(
            new ContactFields(), new ContactFields { Company = "Beispie1 GmbH" }, ContactMergeMode.Analysis, memory);

        var second = ContactFieldMerger.Merge(
            first.Fields, new ContactFields { Company = "Beispiel GmbH" }, ContactMergeMode.Analysis, memory);

        Assert.Equal("Beispiel GmbH", second.Fields.Company);
    }

    [Fact]
    public void Analysis_VomBenutzerGeaendertesFeld_BleibtStehen()
    {
        var memory = new Dictionary<string, string>();
        var first = ContactFieldMerger.Merge(
            new ContactFields(), new ContactFields { Company = "Beispie1 GmbH" }, ContactMergeMode.Analysis, memory);
        var edited = first.Fields with { Company = "Beispiel GmbH & Co. KG" };

        var second = ContactFieldMerger.Merge(
            edited, new ContactFields { Company = "Beispiel GmbH" }, ContactMergeMode.Analysis, memory);

        Assert.Equal("Beispiel GmbH & Co. KG", second.Fields.Company);
    }

    [Fact]
    public void Analysis_BewusstGewaehltesLand_BleibtStehen()
    {
        var memory = new Dictionary<string, string>();
        var current = new ContactFields { Country = "Österreich" };

        var result = ContactFieldMerger.Merge(current, new ContactFields { Country = "Deutschland" }, ContactMergeMode.Analysis, memory);

        Assert.Equal("Österreich", result.Fields.Country);
    }

    [Fact]
    public void Analysis_OhneGedaechtnis_IstEinFehler() =>
        Assert.Throws<ArgumentNullException>(() =>
            ContactFieldMerger.Merge(new ContactFields(), new ContactFields(), ContactMergeMode.Analysis));

    // ---- Hilfen ----

    [Fact]
    public void LeereFelder_LandZaehltNicht()
    {
        var all = new ContactFields
        {
            FirstName = "a", LastName = "b", Company = "c", JobTitle = "d", Email = "e", Phone = "f",
            Mobile = "g", Website = "h", Street = "i", ZipCode = "j", City = "k"
        };

        Assert.False(all.HasEmptyFieldBesidesCountry());
        Assert.True((all with { City = " " }).HasEmptyFieldBesidesCountry());
        Assert.Equal(11, all.CountFilled());
    }

    [Fact]
    public void JedesFeld_LaesstSichLesenUndSetzen()
    {
        var fields = new ContactFields();

        foreach (var name in ContactFields.Names)
        {
            fields = fields.With(name, name);
        }

        Assert.All(ContactFields.Names, name => Assert.Equal(name, fields.Get(name)));
        Assert.Equal(12, ContactFields.Names.Count);
    }

    [Fact]
    public void LeadHinUndZurueck_VerliertNichts()
    {
        var lead = new LocalLead
        {
            FirstName = "a", LastName = "b", Company = "c", JobTitle = "d", Email = "e", Phone = "f",
            Mobile = "g", Website = "h", Street = "i", ZipCode = "j", City = "k", Country = "l"
        };

        var copy = new LocalLead();
        ContactFields.From(lead).ApplyTo(copy);

        Assert.Equal(ContactFields.From(lead), ContactFields.From(copy));
    }
}
