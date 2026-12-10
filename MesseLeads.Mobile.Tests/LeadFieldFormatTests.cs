using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

public sealed class LeadFieldFormatTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kontakt@example.com")]
    [InlineData(" vorname.nachname@beispiel.de ")]
    [InlineData("info@sub.beispiel.co.uk")]
    public void Email_Gueltig(string? value) => Assert.True(LeadFieldFormat.IsValidEmail(value));

    [Theory]
    [InlineData("kontakt@example")]
    [InlineData("kontakt.example.com")]
    [InlineData("kontakt@@example.com")]
    [InlineData("kon takt@example.com")]
    [InlineData("kontakt@example.c")]
    public void Email_Ungueltig(string value) => Assert.False(LeadFieldFormat.IsValidEmail(value));

    [Theory]
    [InlineData(null)]
    [InlineData("+49 30 1234567")]
    [InlineData("+49 (0) 30 / 123 45-67")]
    [InlineData("030.1234567")]
    [InlineData("0151 23456789")]
    public void Telefon_Gueltig(string? value) => Assert.True(LeadFieldFormat.IsValidPhone(value));

    [Theory]
    [InlineData("12345")]
    [InlineData("030 12a4567")]
    [InlineData("49+ 30 1234567")]
    [InlineData("+49 30 1234567 ext 5")]
    [InlineData("123456789012345678901")]
    public void Telefon_Ungueltig(string value) => Assert.False(LeadFieldFormat.IsValidPhone(value));

    [Theory]
    [InlineData("10115", "Deutschland")]
    [InlineData("10115", "DE")]
    [InlineData("1010", "Österreich")]
    [InlineData("8001", "Schweiz")]
    [InlineData("1012 AB", "Niederlande")]
    [InlineData("SW1A 1AA", "Vereinigtes Königreich")]
    [InlineData("ABC", "")]
    [InlineData("", "Deutschland")]
    public void Plz_Gueltig(string value, string country) =>
        Assert.True(LeadFieldFormat.IsValidZipCode(value, country));

    [Theory]
    [InlineData("1011", "Deutschland")]
    [InlineData("101155", "Germany")]
    [InlineData("10115", "Österreich")]
    [InlineData("D-10115", "Deutschland")]
    [InlineData("1012", "Niederlande")]
    public void Plz_Ungueltig(string value, string country) =>
        Assert.False(LeadFieldFormat.IsValidZipCode(value, country));
}
