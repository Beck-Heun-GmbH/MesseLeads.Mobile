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

    // ---- QR-Code: fuellt Leeres, fragt bei Abweichungen ----

    [Fact]
    public void Code_FuelltLeereFelder_UndMeldetAbweichungenAlsKonflikt()
    {
        var incoming = new ContactFields { Company = "Neue AG", Phone = "+49 30 123456" };

        var result = ContactFieldMerger.Merge(Filled, incoming, ContactMergeMode.Code, incomingSource: ContactFieldSource.Code);

        Assert.Equal("Beispiel GmbH", result.Fields.Company);
        Assert.Equal("+49 30 123456", result.Fields.Phone);
        Assert.Equal(1, result.Changed);
        Assert.Equal(["Phone"], result.Taken);

        var conflict = Assert.Single(result.Conflicts);
        Assert.Equal(new ContactFieldConflict("Company", "Beispiel GmbH", "Neue AG", ContactFieldSource.Code), conflict);
    }

    [Fact]
    public void Code_LeererWert_UeberschreibtNichts_UndMeldetNichts()
    {
        var incoming = new ContactFields { FirstName = "  ", Email = "" };

        var result = ContactFieldMerger.Merge(Filled, incoming, ContactMergeMode.Code);

        Assert.Equal(Filled, result.Fields);
        Assert.Equal(0, result.Changed);
        Assert.Empty(result.Conflicts);
    }

    [Fact]
    public void Code_ErsetztDasVorbelegteLand_OhneZuFragen()
    {
        var result = ContactFieldMerger.Merge(
            Filled,
            new ContactFields { Country = "Österreich" },
            ContactMergeMode.Code,
            placeholders: new HashSet<string> { "Country" });

        Assert.Equal("Österreich", result.Fields.Country);
        Assert.Empty(result.Conflicts);
    }

    [Fact]
    public void Code_GewaehltesLand_WirdNichtStillErsetzt()
    {
        var result = ContactFieldMerger.Merge(Filled, new ContactFields { Country = "Österreich" }, ContactMergeMode.Code);

        Assert.Equal("Deutschland", result.Fields.Country);
        Assert.Equal("Country", Assert.Single(result.Conflicts).Field);
    }

    [Fact]
    public void Code_GleicherWertAndersGeschrieben_IstKeinKonflikt()
    {
        var current = Filled with { Phone = "0211 1234567", Email = "Kontakt@Example.com", Website = "https://www.example.com/" };
        var incoming = new ContactFields { Phone = "+49 211 1234567", Email = "kontakt@example.com", Website = "example.com" };

        var result = ContactFieldMerger.Merge(current, incoming, ContactMergeMode.Code);

        Assert.Empty(result.Conflicts);
        Assert.Equal("0211 1234567", result.Fields.Phone);
    }

    [Fact]
    public void Code_ZweiterScan_SelberWert_IstUebernommenOhneAenderung()
    {
        var result = ContactFieldMerger.Merge(Filled, new ContactFields { FirstName = "Vorname" }, ContactMergeMode.Code);

        Assert.Equal(["FirstName"], result.Taken);
        Assert.Equal(0, result.Changed);
        Assert.Empty(result.Conflicts);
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
        Assert.Equal("Beispiel GmbH", Assert.Single(second.Conflicts).Incoming);
    }

    [Fact]
    public void Analysis_ErgebnisGleichDemErstenLauf_ErsetztUndMeldetNichts()
    {
        var memory = new Dictionary<string, string>();
        var first = ContactFieldMerger.Merge(
            new ContactFields(), new ContactFields { Company = "Beispiel GmbH" }, ContactMergeMode.Analysis, memory);

        var second = ContactFieldMerger.Merge(
            first.Fields, new ContactFields { Company = "Beispiel GmbH" }, ContactMergeMode.Analysis, memory);

        Assert.Empty(second.Conflicts);
        Assert.Equal(0, second.Changed);
    }

    [Fact]
    public void Analysis_VorbelegtesLand_BleibtWieBisher_OhneKonflikt()
    {
        var memory = new Dictionary<string, string>();

        var result = ContactFieldMerger.Merge(
            new ContactFields { Country = "Deutschland" },
            new ContactFields { Country = "Germany" },
            ContactMergeMode.Analysis,
            memory,
            new HashSet<string> { "Country" });

        Assert.Equal("Deutschland", result.Fields.Country);
        Assert.Empty(result.Conflicts);
    }

    [Fact]
    public void FillEmpty_MeldetNieEinenKonflikt()
    {
        var result = ContactFieldMerger.Merge(Filled, new ContactFields { FirstName = "Anders" }, ContactMergeMode.FillEmpty);

        Assert.Empty(result.Conflicts);
    }

    // ---- Vergleich und Herkunft ----

    [Theory]
    [InlineData("Phone", "+49 211 1234567", "0211 1234567", true)]
    [InlineData("Phone", "0049 211 1234567", "0211-123 45 67", true)]
    [InlineData("Phone", "0211 1234567", "0211 7654321", false)]
    [InlineData("Mobile", "123", "0123", false)]
    [InlineData("Website", "http://example.com", "www.example.com/", true)]
    [InlineData("Website", "example.com", "example.org", false)]
    [InlineData("Company", "Beispiel  GmbH", " beispiel gmbh", true)]
    [InlineData("Company", "Beispiel GmbH", "Beispiel AG", false)]
    public void Vergleich_ErkenntGleicheWerte(string field, string left, string right, bool expected) =>
        Assert.Equal(expected, ContactValueComparer.AreEquivalent(field, left, right));

    [Fact]
    public void Herkunft_HinUndZurueck()
    {
        var sources = ContactFieldSources.Empty
            .With("FirstName", ContactFieldSource.Code)
            .With("Email", ContactFieldSource.CardText)
            .With("City", ContactFieldSource.Manual);

        var copy = ContactFieldSources.Parse(sources.Serialize());

        Assert.Equal(ContactFieldSource.Code, copy.Get("FirstName"));
        Assert.Equal(ContactFieldSource.CardText, copy.Get("Email"));
        Assert.Equal(ContactFieldSource.Manual, copy.Get("City"));
        Assert.Equal(ContactFieldSource.None, copy.Get("Phone"));
        Assert.True(copy.HasRecognizedField);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kein json")]
    [InlineData("{\"Unbekannt\":\"Code\",\"Email\":\"Quatsch\"}")]
    public void Herkunft_Unlesbar_GiltAlsUnbekannt(string? json)
    {
        var sources = ContactFieldSources.Parse(json);

        Assert.Equal(ContactFieldSource.None, sources.Get("Email"));
        Assert.False(sources.HasRecognizedField);
    }

    [Fact]
    public void Herkunft_NurVonHand_ZaehltNichtAlsErkannt() =>
        Assert.False(ContactFieldSources.Empty.With("FirstName", ContactFieldSource.Manual).HasRecognizedField);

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
