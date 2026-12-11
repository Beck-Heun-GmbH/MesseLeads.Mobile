using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

public sealed class LeadDuplicateMatcherTests
{
    private static readonly Guid Current = Guid.NewGuid();

    private static LocalLead Existing(string? email = null, string? first = null, string? last = null, string? company = null) => new()
    {
        LocalId = Guid.NewGuid(),
        Email = email,
        FirstName = first,
        LastName = last,
        Company = company
    };

    [Fact]
    public void GleicheEmail_OhneRuecksichtAufSchreibweise()
    {
        var existing = Existing(email: "Kontakt@Example.com");

        var match = LeadDuplicateMatcher.Find(Current, " kontakt@example.com ", null, null, null, [existing]);

        Assert.NotNull(match);
        Assert.Same(existing, match.Lead);
        Assert.Equal(LeadDuplicateReason.Email, match.Reason);
    }

    [Fact]
    public void GleicherNameUndFirma_OhneSatzzeichen()
    {
        var existing = Existing(first: "Vorname", last: "Nachname", company: "Beispiel GmbH");

        var match = LeadDuplicateMatcher.Find(Current, null, "vorname", "NACHNAME", "beispiel gmbh.", [existing]);

        Assert.NotNull(match);
        Assert.Equal(LeadDuplicateReason.NameAndCompany, match.Reason);
    }

    [Fact]
    public void NameAllein_IstKeinTreffer()
    {
        var existing = Existing(first: "Vorname", last: "Nachname", company: "Beispiel GmbH");

        Assert.Null(LeadDuplicateMatcher.Find(Current, null, "Vorname", "Nachname", null, [existing]));
        Assert.Null(LeadDuplicateMatcher.Find(Current, null, "Vorname", "Nachname", "Andere AG", [existing]));
    }

    [Fact]
    public void DerEigeneLead_ZaehltNicht()
    {
        var self = Existing(email: "kontakt@example.com");

        Assert.Null(LeadDuplicateMatcher.Find(self.LocalId, "kontakt@example.com", null, null, null, [self]));
    }

    [Fact]
    public void EmailTreffer_GehtVorNamenstreffer()
    {
        var byName = Existing(first: "Vorname", last: "Nachname", company: "Beispiel GmbH");
        var byEmail = Existing(email: "kontakt@example.com");

        var match = LeadDuplicateMatcher.Find(
            Current, "kontakt@example.com", "Vorname", "Nachname", "Beispiel GmbH", [byName, byEmail]);

        Assert.NotNull(match);
        Assert.Same(byEmail, match.Lead);
    }

    [Fact]
    public void LeereEingaben_FindenNichts()
    {
        var existing = Existing();

        Assert.Null(LeadDuplicateMatcher.Find(Current, " ", "", null, null, [existing]));
    }
}
