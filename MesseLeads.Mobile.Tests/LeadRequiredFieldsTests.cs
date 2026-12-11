using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

public sealed class LeadRequiredFieldsTests
{
    [Theory]
    [InlineData("Gender", LeadWizardStepKind.Contact)]
    [InlineData("FirstName", LeadWizardStepKind.Contact)]
    [InlineData("LastName", LeadWizardStepKind.Contact)]
    [InlineData("Company", LeadWizardStepKind.Contact)]
    [InlineData("JobTitle", LeadWizardStepKind.Contact)]
    [InlineData("Email", LeadWizardStepKind.Contact)]
    [InlineData("Phone", LeadWizardStepKind.Contact)]
    [InlineData("Mobile", LeadWizardStepKind.Contact)]
    [InlineData("Website", LeadWizardStepKind.Contact)]
    [InlineData("Street", LeadWizardStepKind.Address)]
    [InlineData("ZipCode", LeadWizardStepKind.Address)]
    [InlineData("City", LeadWizardStepKind.Address)]
    [InlineData("Country", LeadWizardStepKind.Address)]
    public void Serverfeld_WirdImPassendenSchrittGeprueft(string key, LeadWizardStepKind step)
    {
        var fields = new LeadRequiredFields([key]);
        var lead = new LocalLead();
        var property = typeof(LocalLead).GetProperty(key)!;
        property.SetValue(lead, " \t");

        Assert.Equal(step, LeadRequiredFields.StepFor(key));
        Assert.Equal([key], fields.FindMissing(lead, step));
        Assert.Empty(fields.FindMissing(lead, LeadWizardStepKind.LookupGroup));

        property.SetValue(lead, "Eintrag");
        Assert.Empty(fields.FindMissing(lead));
    }

    [Fact]
    public void Konfiguration_UnterscheidetLeereListeVonFehlendemAbruf()
    {
        Assert.Null(LeadRequiredFields.Parse(null));
        Assert.Null(LeadRequiredFields.Parse("null"));
        Assert.Null(LeadRequiredFields.Parse("[null]"));
        Assert.Empty(LeadRequiredFields.Parse("[]")!.FindMissing(new LocalLead()));
    }

    [Fact]
    public void Konfiguration_BehandeltFeldschluesselOhneGrossKleinschreibung()
    {
        var fields = LeadRequiredFields.Parse("[\"email\",\"Email\"]")!;

        Assert.True(fields.Contains("Email"));
        Assert.Equal("email", Assert.Single(fields.FindMissing(new LocalLead())));
        Assert.Empty(fields.FindMissing(new LocalLead { Email = "a@example.com" }));
    }

    [Fact]
    public void UnbekanntesPflichtfeld_BlockiertDenAbschluss()
    {
        var fields = new LeadRequiredFields(["AdditionalField"]);

        Assert.Empty(fields.FindMissing(new LocalLead(), LeadWizardStepKind.Contact));
        Assert.Equal("AdditionalField", Assert.Single(fields.FindMissing(new LocalLead())));
    }

    [Fact]
    public void NotizenAlsPflichtfeld_WerdenIgnoriert()
    {
        var fields = new LeadRequiredFields(["Notes", "LastName"]);
        var lead = new LocalLead { LastName = "Muster" };

        Assert.False(fields.Contains("Notes"));
        Assert.Empty(fields.FindMissing(lead));
    }
}
