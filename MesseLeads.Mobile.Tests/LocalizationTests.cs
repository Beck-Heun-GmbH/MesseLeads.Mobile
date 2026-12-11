using System.Text.RegularExpressions;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Haelt die Texttabelle zusammen: zu jedem deutschen Text gehoert ein
/// englischer, und beide setzen dieselben Werte ein.
/// </summary>
/// <remarks>
/// Ein fehlender Platzhalter faellt sonst erst auf, wenn die Zeile auf dem
/// Geraet steht - und ein zu viel eingesetzter wirft dort eine Ausnahme
/// mitten im Erfassen.
/// </remarks>
public sealed class LocalizationTests
{
    [Fact]
    public void JederEintrag_HatBeideSprachen()
    {
        var leer = AppTexts.All
            .Where(x => string.IsNullOrWhiteSpace(x.Value.De) || string.IsNullOrWhiteSpace(x.Value.En))
            .Select(x => x.Key)
            .ToList();

        Assert.Empty(leer);
    }

    [Fact]
    public void BeideSprachen_NutzenDieselbenPlatzhalter()
    {
        var abweichend = AppTexts.All
            .Where(x => !Platzhalter(x.Value.De).SetEquals(Platzhalter(x.Value.En)))
            .Select(x => x.Key)
            .ToList();

        Assert.Empty(abweichend);
    }

    [Fact]
    public void Tabelle_IstVollstaendigZusammengesetzt()
    {
        // Die Teiltabellen liegen in eigenen Dateien; wird eine beim
        // Zusammensetzen vergessen, faellt es hier auf.
        Assert.True(AppTexts.All.Count > 300);
        Assert.Contains("Login_Submit", AppTexts.All.Keys);
        Assert.Contains("Settings_Logout", AppTexts.All.Keys);
        Assert.Contains("Wizard_Save", AppTexts.All.Keys);
    }

    [Theory]
    [InlineData("de", false)]
    [InlineData("DE", false)]
    [InlineData("en", true)]
    [InlineData("EN", true)]
    [InlineData(null, false)]
    [InlineData("fr", false)]
    public void For_KenntNurDeutschUndEnglisch(string? code, bool erwartetEnglisch)
    {
        Assert.Equal(erwartetEnglisch, AppLanguage.For(code).IsEnglish);
    }

    [Theory]
    [InlineData("de-DE", false)]
    [InlineData("de-AT", false)]
    [InlineData("de_CH", false)]
    [InlineData("de", false)]
    [InlineData("en-US", true)]
    [InlineData("fr-FR", true)]
    [InlineData("pl", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void ForDevice_DeutschNurFuerDeutscheGeraete(string? tag, bool erwartetEnglisch)
    {
        Assert.Equal(erwartetEnglisch, AppLanguage.ForDevice(tag).IsEnglish);
    }

    [Fact]
    public void Localize_NimmtDasGepflegteEnglischeFeld()
    {
        Assert.Equal("Industries", AppLanguage.English.Localize("Branchen", "Industries"));
    }

    [Fact]
    public void Localize_FaelltAufDasWoerterbuchZurueck()
    {
        // Nichts gepflegt, aber ein Standardeintrag: das Woerterbuch von
        // Portal und App kennt ihn.
        Assert.Equal("Industries", AppLanguage.English.Localize("Branchen", null));
    }

    [Fact]
    public void Localize_BehaeltDenDeutschenTextOhneUebersetzung()
    {
        Assert.Equal("Hallenbau Nord", AppLanguage.English.Localize("Hallenbau Nord", ""));
        Assert.Equal("Branchen", AppLanguage.German.Localize("Branchen", "Industries"));
    }

    [Fact]
    public void Get_LiefertDenSchluesselWennNichtsGepflegtIst()
    {
        Assert.Equal("Gibt_Es_Nicht", AppTexts.Get(AppLanguage.German, "Gibt_Es_Nicht"));
    }

    private static HashSet<string> Platzhalter(string text) =>
        Regex.Matches(text, @"\{\d+\}").Select(x => x.Value).ToHashSet();
}
