using System.Text;
using MesseLeads.Mobile.Services;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Testfaelle mit Beispieldaten, wie sie reale QR-Codes liefern:
/// Apple Kontakte (vCard 3.0 mit Gruppenpraefixen), Outlook (vCard 2.1 mit
/// Quoted-Printable und ISO-8859-1), Android (vCard 4.0) sowie MECARD und
/// BIZCARD aus gaengigen QR-Generatoren.
/// </summary>
public sealed class VCardParserServiceTests
{
    private readonly VCardParserService _parser = new();

    // ------------------------------------------------ Apple-Gruppenpraefixe

    [Fact]
    public void Parse_AppleVCardMitGruppenpraefix_LiestAlleFelder()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            N:Müller;Hans;;;
            FN:Hans Müller
            ORG:Beck+Heun GmbH;Vertrieb
            TITLE:Vertriebsleiter
            item1.EMAIL;type=INTERNET;type=WORK;type=pref:hans.mueller@beispiel.de
            item2.TEL;type=WORK;type=VOICE;type=pref:+49 6123 4567
            item1.ADR;type=WORK;type=pref:;;Industriestraße 1;Mainz;;55116;Deutschland
            item1.X-ABADR:de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.True(result.HasContactData);
        Assert.Equal("Hans", result.FirstName);
        Assert.Equal("Müller", result.LastName);
        Assert.Equal("Beck+Heun GmbH", result.Company);
        Assert.Equal("Vertriebsleiter", result.JobTitle);
        Assert.Equal("hans.mueller@beispiel.de", result.Email);
        Assert.Equal("+49 6123 4567", result.Phone);
        Assert.Equal("Industriestraße 1", result.Street);
        Assert.Equal("Mainz", result.City);
        Assert.Equal("55116", result.ZipCode);
        Assert.Equal("Deutschland", result.Country);
    }

    // --------------------------------------- Quoted-Printable und Zeichensatz

    [Fact]
    public void Parse_QuotedPrintableMitIso88591_LiefertKorrekteUmlaute()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:2.1
            N;CHARSET=ISO-8859-1;ENCODING=QUOTED-PRINTABLE:M=FCller;J=F6rg;;;
            ORG;CHARSET=ISO-8859-1;ENCODING=QUOTED-PRINTABLE:Gr=FCn und Wei=DF GmbH
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Jörg", result.FirstName);
        Assert.Equal("Müller", result.LastName);
        Assert.Equal("Grün und Weiß GmbH", result.Company);
    }

    [Fact]
    public void Parse_QuotedPrintableMitUtf8_LiefertKorrekteUmlaute()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:2.1
            N;CHARSET=UTF-8;ENCODING=QUOTED-PRINTABLE:M=C3=BCller;Hans;;;
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Hans", result.FirstName);
        Assert.Equal("Müller", result.LastName);
    }

    [Fact]
    public void Parse_QuotedPrintableOhneDeklaration_BleibtUnveraendert()
    {
        // Ohne ENCODING ist "=4F" kein Hexwert, sondern Teil der Adresse.
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            URL:https://www.beispiel.de/index.php?id=4F&lang=de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("https://www.beispiel.de/index.php?id=4F&lang=de", result.Website);
    }

    [Fact]
    public void Parse_QuotedPrintableMitSoftLineBreak_SetztZeilenZusammen()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:2.1
            N;CHARSET=ISO-8859-1;ENCODING=QUOTED-PRINTABLE:Sch=
            mitt;Anna;;;
            ADR;CHARSET=ISO-8859-1;ENCODING=QUOTED-PRINTABLE;HOME:;;Lange Stra=
            =DFe 12;K=F6ln;;50667;Deutschland
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Anna", result.FirstName);
        Assert.Equal("Schmitt", result.LastName);
        Assert.Equal("Lange Straße 12", result.Street);
        Assert.Equal("Köln", result.City);
        Assert.Equal("50667", result.ZipCode);
    }

    [Fact]
    public void Parse_Utf8AlsLatin1Gelesen_WirdRepariert()
    {
        const string original = """
            BEGIN:VCARD
            VERSION:3.0
            N:Müller;Jörg;;;
            ORG:Grün und Weiß GmbH
            END:VCARD
            """;

        // Genau das liefert ein QR-Leser, wenn der Code UTF-8-Bytes ohne
        // ECI-Kennzeichnung traegt.
        var mojibake = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(original));
        Assert.Contains("MÃ¼ller", mojibake, StringComparison.Ordinal);

        var result = _parser.Parse(mojibake);

        Assert.Equal("Jörg", result.FirstName);
        Assert.Equal("Müller", result.LastName);
        Assert.Equal("Grün und Weiß GmbH", result.Company);
    }

    [Fact]
    public void Parse_Latin1Umlaute_BleibenUnveraendert()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            N:Müller;Jörg;;;
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Jörg", result.FirstName);
        Assert.Equal("Müller", result.LastName);
    }

    // ------------------------------------------------------- Maskierungen

    [Fact]
    public void Parse_MaskierteTrennzeichen_ErzeugenKeineNeuenFelder()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            ORG:Schmitt \; Partner GmbH;Vertrieb
            ADR:;;Haupt\, und Nebenstraße 3;Wiesbaden;;65183;DE
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Schmitt ; Partner GmbH", result.Company);
        Assert.Equal("Haupt, und Nebenstraße 3", result.Street);
        Assert.Equal("Wiesbaden", result.City);
        Assert.Equal("65183", result.ZipCode);
    }

    [Fact]
    public void Parse_GefalteteZeile_WirdZusammengesetzt()
    {
        const string content = "BEGIN:VCARD\r\nVERSION:3.0\r\nN:Schmidt-Hohenst\r\n ein;Karl;;;\r\nEND:VCARD";

        var result = _parser.Parse(content);

        Assert.Equal("Karl", result.FirstName);
        Assert.Equal("Schmidt-Hohenstein", result.LastName);
    }

    // ------------------------------------------------ Telefon und Bewertung

    [Fact]
    public void Parse_FaxVorTelefon_WirdNichtAlsTelefonUebernommen()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            TEL;TYPE=WORK,FAX:+49 6123 9999
            TEL;TYPE=WORK,VOICE:+49 6123 4567
            TEL;TYPE=CELL:+49 170 1234567
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("+49 6123 4567", result.Phone);
        Assert.Equal("+49 170 1234567", result.Mobile);
    }

    [Fact]
    public void Parse_NurFaxnummer_LaesstTelefonLeer()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            TEL;TYPE=FAX:+49 6123 9999
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Null(result.Phone);
        Assert.Null(result.Mobile);
    }

    [Fact]
    public void Parse_MehrereNummern_BevorzugtPref()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            TEL;TYPE=HOME:+49 6123 1111
            TEL;TYPE=WORK;TYPE=PREF:+49 6123 2222
            EMAIL;TYPE=HOME:privat@beispiel.de
            EMAIL;TYPE=WORK;TYPE=PREF:arbeit@beispiel.de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("+49 6123 2222", result.Phone);
        Assert.Equal("arbeit@beispiel.de", result.Email);
    }

    [Fact]
    public void Parse_OhnePref_BevorzugtGeschaeftlich()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            TEL;TYPE=HOME:+49 6123 1111
            TEL;TYPE=WORK:+49 6123 2222
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("+49 6123 2222", result.Phone);
    }

    [Fact]
    public void Parse_NurMobilnummer_FuelltAuchDasTelefonfeld()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            TEL;TYPE=CELL:+49 170 1234567
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("+49 170 1234567", result.Mobile);
        Assert.Equal("+49 170 1234567", result.Phone);
    }

    [Fact]
    public void Parse_MehrereAdressen_UebernimmtDieGeschaeftlicheAmStueck()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            ADR;TYPE=HOME:;;Privatweg 2;Hofheim;;65719;DE
            ADR;TYPE=WORK:;;Industriestraße 1;Mainz;;55116;DE
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Industriestraße 1", result.Street);
        Assert.Equal("Mainz", result.City);
        Assert.Equal("55116", result.ZipCode);
    }

    // ------------------------------------------------------------ vCard 4.0

    [Fact]
    public void Parse_VCard40MitTelUri_EntferntDasSchema()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:4.0
            N:Weber;Lena;;;
            FN:Lena Weber
            TEL;VALUE=uri;TYPE="voice,work";PREF=1:tel:+4961234567
            TEL;VALUE=uri;TYPE="cell":tel:+491701234567;phone-context=+49
            EMAIL;PREF=1:lena.weber@beispiel.de
            URL:https://beispiel.de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Lena", result.FirstName);
        Assert.Equal("Weber", result.LastName);
        Assert.Equal("+4961234567", result.Phone);
        Assert.Equal("+491701234567", result.Mobile);
        Assert.Equal("lena.weber@beispiel.de", result.Email);
        Assert.Equal("https://beispiel.de", result.Website);
    }

    // --------------------------------------------------------- Anzeigename

    [Fact]
    public void Parse_OhneStrukturiertenNamen_ZerlegtDenAnzeigenamen()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Müller, Hans
            EMAIL:hans@beispiel.de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Hans", result.FirstName);
        Assert.Equal("Müller", result.LastName);
    }

    [Fact]
    public void Parse_AnzeigenameMitTitel_EntferntDenTitel()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Dr. Anna Schneider
            EMAIL:anna@beispiel.de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Anna", result.FirstName);
        Assert.Equal("Schneider", result.LastName);
    }

    // ------------------------------------------------------ MECARD, BIZCARD

    [Fact]
    public void Parse_MeCard_LiestAlleFelder()
    {
        const string content =
            "MECARD:N:Mustermann,Max;ORG:Beispiel GmbH;TITLE:Einkauf;" +
            "TEL:+4961234567;TEL:+491701234567;EMAIL:max@beispiel.de;" +
            "URL:https://beispiel.de;" +
            "ADR:,,Hauptstraße 1,Musterstadt,,65183,Deutschland;;";

        var result = _parser.Parse(content);

        Assert.Equal("Max", result.FirstName);
        Assert.Equal("Mustermann", result.LastName);
        Assert.Equal("Beispiel GmbH", result.Company);
        Assert.Equal("Einkauf", result.JobTitle);
        Assert.Equal("+4961234567", result.Phone);
        Assert.Equal("+491701234567", result.Mobile);
        Assert.Equal("max@beispiel.de", result.Email);
        Assert.Equal("https://beispiel.de", result.Website);
        Assert.Equal("Hauptstraße 1", result.Street);
        Assert.Equal("Musterstadt", result.City);
        Assert.Equal("65183", result.ZipCode);
        Assert.Equal("Deutschland", result.Country);
    }

    [Fact]
    public void Parse_MeCardMitEinzeiligerAdresse_LegtSieInDieStrasse()
    {
        const string content = "MECARD:N:Mustermann,Max;ADR:Hauptstraße 1 65183 Wiesbaden;;";

        var result = _parser.Parse(content);

        Assert.Equal("Hauptstraße 1 65183 Wiesbaden", result.Street);
        Assert.Null(result.City);
    }

    [Fact]
    public void Parse_BizCard_LiestNamenUndNummernOhneFax()
    {
        const string content =
            "BIZCARD:N:Max;X:Mustermann;T:Vertrieb;C:Beispiel GmbH;" +
            "A:Hauptstraße 1;B:+4961234567;F:+4961239999;E:max@beispiel.de;;";

        var result = _parser.Parse(content);

        Assert.Equal("Max", result.FirstName);
        Assert.Equal("Mustermann", result.LastName);
        Assert.Equal("Vertrieb", result.JobTitle);
        Assert.Equal("Beispiel GmbH", result.Company);
        Assert.Equal("Hauptstraße 1", result.Street);
        Assert.Equal("+4961234567", result.Phone);
        Assert.Equal("max@beispiel.de", result.Email);
        Assert.Null(result.Mobile);
    }

    // ------------------------------------------------------------ Einzel-URI

    [Fact]
    public void Parse_ReineWebadresse_WirdAlsWebseiteUebernommen()
    {
        var result = _parser.Parse("https://messe.beispiel.de/lead/4711");

        Assert.True(result.HasContactData);
        Assert.Equal("https://messe.beispiel.de/lead/4711", result.Website);
    }

    [Fact]
    public void Parse_MailtoUri_WirdAlsEmailUebernommen()
    {
        var result = _parser.Parse("mailto:info@beispiel.de");

        Assert.Equal("info@beispiel.de", result.Email);
    }

    [Fact]
    public void Parse_TelUri_WirdAlsTelefonUebernommen()
    {
        var result = _parser.Parse("tel:+4961234567");

        Assert.Equal("+4961234567", result.Phone);
    }

    [Fact]
    public void Parse_WebadresseOhneSchema_WirdErgaenzt()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            FN:Testkontakt
            URL:www.beispiel.de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("https://www.beispiel.de", result.Website);
    }

    // ------------------------------------------------------------ Grenzfaelle

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_LeererInhalt_LiefertLeeresErgebnis(string? content)
    {
        var result = _parser.Parse(content);

        Assert.False(result.HasContactData);
        Assert.Equal(string.Empty, result.RawContent);
    }

    [Fact]
    public void Parse_FremdesFormat_LiefertKeineKontaktdatenBehaeltAberDenRohtext()
    {
        const string content = "WIFI:S:Messegast;T:WPA;P:geheim;;";

        var result = _parser.Parse(content);

        Assert.False(result.HasContactData);
        Assert.Equal(content, result.RawContent);
    }

    [Fact]
    public void Parse_LeereVCard_LiefertKeineKontaktdaten()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.False(result.HasContactData);
    }

    [Fact]
    public void Parse_VCardMitBase64Foto_IgnoriertDasFotoUndLiestDenRest()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            N:Weber;Lena;;;
            PHOTO;ENCODING=b;TYPE=JPEG:/9j/4AAQSkZJRgABAQEASABIAAD
             /2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0a
            EMAIL:lena@beispiel.de
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal("Lena", result.FirstName);
        Assert.Equal("Weber", result.LastName);
        Assert.Equal("lena@beispiel.de", result.Email);
    }

    [Fact]
    public void Parse_BehaeltDenRohtextUnveraendert()
    {
        const string content = """
            BEGIN:VCARD
            VERSION:3.0
            N:Weber;Lena;;;
            END:VCARD
            """;

        var result = _parser.Parse(content);

        Assert.Equal(content, result.RawContent);
    }
}
