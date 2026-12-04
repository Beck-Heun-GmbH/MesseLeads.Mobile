using System.Text.Json;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Haelt die Vollstaendigkeitsregel der Entwurfsliste fest.
/// </summary>
/// <remarks>
/// Die Regel ist eine Festlegung der App, keine Vorgabe von Wizard oder
/// Server - deshalb gehoert sie festgenagelt. Aendert sie sich, sollen diese
/// Tests es merken und nicht erst ein Benutzer auf der Messe.
/// </remarks>
public sealed class LeadCompletenessTests
{
    [Fact]
    public void Evaluate_LeererLead_MeldetAlleDreiLuecken()
    {
        var result = LeadCompleteness.Evaluate(new LocalLead());

        Assert.False(result.IsComplete);
        Assert.Equal(
            ["Lead_MissingCompanyOrName", "Lead_MissingEmailOrPhone", "Lead_MissingSelection"],
            result.Missing);
    }

    [Fact]
    public void Evaluate_FirmaMailUndAuswahl_IstVollstaendig()
    {
        var lead = new LocalLead
        {
            Company = "Beck+Heun GmbH",
            Email = "kontakt@beispiel.de",
            SelectionsJson = BuildSelections(("interesse", "rollladen"))
        };

        var result = LeadCompleteness.Evaluate(lead);

        Assert.True(result.IsComplete);
        Assert.Equal("Vollständig", result.Text(AppLanguage.German));
        Assert.Equal("Complete", result.Text(AppLanguage.English));
    }

    [Fact]
    public void Evaluate_NurNachname_ZaehltAlsName()
    {
        var lead = new LocalLead
        {
            LastName = "Müller",
            Phone = "+49 6123 4567",
            SelectionsJson = BuildSelections(("interesse", "rollladen"))
        };

        Assert.True(LeadCompleteness.Evaluate(lead).IsComplete);
    }

    [Fact]
    public void Evaluate_NurVorname_ZaehltNichtAlsName()
    {
        var lead = new LocalLead
        {
            FirstName = "Hans",
            Phone = "+49 6123 4567",
            SelectionsJson = BuildSelections(("interesse", "rollladen"))
        };

        var result = LeadCompleteness.Evaluate(lead);

        Assert.False(result.IsComplete);
        Assert.Contains("Lead_MissingCompanyOrName", result.Missing);
    }

    [Theory]
    [InlineData("kontakt@beispiel.de", null, null)]
    [InlineData(null, "+49 6123 4567", null)]
    [InlineData(null, null, "+49 170 1234567")]
    public void Evaluate_EinRueckkanalGenuegt(string? email, string? phone, string? mobile)
    {
        var lead = new LocalLead
        {
            Company = "Beck+Heun GmbH",
            Email = email,
            Phone = phone,
            Mobile = mobile,
            SelectionsJson = BuildSelections(("interesse", "rollladen"))
        };

        Assert.True(LeadCompleteness.Evaluate(lead).IsComplete);
    }

    [Fact]
    public void Evaluate_LeeresFeldMitLeerzeichen_ZaehltNichtAlsAusgefuellt()
    {
        var lead = new LocalLead
        {
            Company = "   ",
            Email = "\t",
            SelectionsJson = BuildSelections(("interesse", "rollladen"))
        };

        var result = LeadCompleteness.Evaluate(lead);

        Assert.False(result.IsComplete);
        Assert.Equal(["Lead_MissingCompanyOrName", "Lead_MissingEmailOrPhone"], result.Missing);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("kein json")]
    [InlineData(null)]
    public void Evaluate_OhneBrauchbareAuswahl_MeldetAuswahlAlsFehlend(string? selectionsJson)
    {
        var lead = new LocalLead
        {
            Company = "Beck+Heun GmbH",
            Email = "kontakt@beispiel.de",
            SelectionsJson = selectionsJson!
        };

        var result = LeadCompleteness.Evaluate(lead);

        Assert.False(result.IsComplete);
        Assert.Equal(["Lead_MissingSelection"], result.Missing);
    }

    [Fact]
    public void Text_NenntAlleLuecken()
    {
        var result = LeadCompleteness.Evaluate(new LocalLead { Company = "Beck+Heun GmbH" });

        Assert.Equal("Fehlt: E-Mail oder Telefon · Auswahl", result.Text(AppLanguage.German));
        Assert.Equal("Missing: Email or phone · Selection", result.Text(AppLanguage.English));
    }

    private static string BuildSelections(params (string Group, string Key)[] selections)
    {
        return JsonSerializer.Serialize(
            selections.Select(x => new LocalSelection { Group = x.Group, Key = x.Key }));
    }
}
