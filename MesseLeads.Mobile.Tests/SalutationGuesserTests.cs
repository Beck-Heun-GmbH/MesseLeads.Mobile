using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

public sealed class SalutationGuesserTests
{
    [Theory]
    [InlineData("Thomas", Salutations.Male)]
    [InlineData("Anna", Salutations.Female)]
    [InlineData("  sabine  ", Salutations.Female)]
    [InlineData("MICHAEL", Salutations.Male)]
    public void EindeutigeVornamen(string firstName, string expected)
    {
        Assert.Equal(expected, SalutationGuesser.Guess(firstName));
    }

    [Theory]
    [InlineData("Hans-Peter", Salutations.Male)]
    [InlineData("Anna Lena", Salutations.Female)]
    [InlineData("Maria-Theresa", Salutations.Female)]
    public void Doppelnamen_ZaehltDerErsteTeil(string firstName, string expected)
    {
        Assert.Equal(expected, SalutationGuesser.Guess(firstName));
    }

    [Theory]
    [InlineData("Jürgen")]
    [InlineData("Juergen")]
    [InlineData("René")]
    [InlineData("Rene")]
    [InlineData("Björn")]
    public void UmlauteUndAkzente_WerdenVereinheitlicht(string firstName)
    {
        Assert.Equal(Salutations.Male, SalutationGuesser.Guess(firstName));
    }

    [Theory]
    [InlineData("Andrea")]
    [InlineData("Kim")]
    [InlineData("Alex")]
    [InlineData("Sascha")]
    [InlineData("Simone")]
    [InlineData("Nicola")]
    [InlineData("Robin")]
    public void Mehrdeutige_BekommenKeinenVorschlag(string firstName)
    {
        Assert.Null(SalutationGuesser.Guess(firstName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("M.")]
    [InlineData("Xyzabc")]
    [InlineData("Dr.")]
    public void LeerAbgekuerztOderUnbekannt_KeinVorschlag(string? firstName)
    {
        Assert.Null(SalutationGuesser.Guess(firstName));
    }
}
