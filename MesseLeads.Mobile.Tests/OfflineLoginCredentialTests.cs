using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Der Nachweis entscheidet, wer ohne Verbindung in die App kommt. Die Tests
/// halten die drei Zusagen fest: richtiges Passwort oeffnet, falsches nicht,
/// und nach sieben Tagen ohne Online-Anmeldung ist Schluss.
/// </summary>
public class OfflineLoginCredentialTests
{
    private static OfflineLoginCredential CreateCredential(
        string userName = "testbenutzer",
        string password = "Geheim!2026",
        DateTime? lastOnlineLoginUtc = null)
    {
        return OfflineLoginCredential.Create(
            userName,
            password,
            userId: 42,
            displayName: "Test Benutzer",
            isAdmin: false,
            lastOnlineLoginUtc: lastOnlineLoginUtc ?? DateTime.UtcNow);
    }

    [Fact]
    public void Matches_AkzeptiertDasRichtigePasswort()
    {
        var credential = CreateCredential();

        Assert.True(credential.Matches("testbenutzer", "Geheim!2026"));
    }

    [Fact]
    public void Matches_LehntFalschesPasswortAb()
    {
        var credential = CreateCredential();

        Assert.False(credential.Matches("testbenutzer", "Geheim!2025"));
    }

    [Fact]
    public void Matches_LehntAnderenBenutzerAb()
    {
        var credential = CreateCredential();

        Assert.False(credential.Matches("anderer.benutzer", "Geheim!2026"));
    }

    /// <summary>
    /// Benutzernamen tippt niemand zweimal gleich. Gross- und Kleinschreibung
    /// darf deshalb nicht ueber den Zugang entscheiden - das Passwort schon.
    /// </summary>
    [Fact]
    public void Matches_IgnoriertGrossUndKleinschreibungImBenutzernamen()
    {
        var credential = CreateCredential();

        Assert.True(credential.Matches("TestBenutzer", "Geheim!2026"));
    }

    [Fact]
    public void Matches_IgnoriertLeerzeichenUmDenBenutzernamen()
    {
        var credential = CreateCredential(userName: "  testbenutzer  ");

        Assert.True(credential.Matches("testbenutzer", "Geheim!2026"));
    }

    [Fact]
    public void Matches_LehntLeeresPasswortAb()
    {
        var credential = CreateCredential();

        Assert.False(credential.Matches("testbenutzer", ""));
    }

    /// <summary>
    /// Gleiches Passwort, anderer Abdruck: Das Salz wird je Anmeldung neu
    /// gezogen. Sonst liesse sich an zwei Geraeten erkennen, dass dasselbe
    /// Passwort dahintersteht.
    /// </summary>
    [Fact]
    public void Create_ZiehtJedesMalEinNeuesSalz()
    {
        var first = CreateCredential();
        var second = CreateCredential();

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.Hash, second.Hash);
        Assert.True(second.Matches("testbenutzer", "Geheim!2026"));
    }

    [Fact]
    public void Create_SpeichertDasPasswortNirgends()
    {
        var credential = CreateCredential();

        Assert.DoesNotContain("Geheim!2026", credential.Hash, StringComparison.Ordinal);
        Assert.DoesNotContain("Geheim!2026", credential.Salt, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidUntilUtc_LiegtSiebenTageNachDerLetztenOnlineAnmeldung()
    {
        var lastOnline = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var credential = CreateCredential(lastOnlineLoginUtc: lastOnline);

        Assert.Equal(lastOnline.AddDays(7), credential.ValidUntilUtc);
    }

    [Fact]
    public void IsExpiredAt_GiltInnerhalbDerFristNoch()
    {
        var lastOnline = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var credential = CreateCredential(lastOnlineLoginUtc: lastOnline);

        Assert.False(credential.IsExpiredAt(lastOnline.AddDays(6).AddHours(23)));
    }

    [Fact]
    public void IsExpiredAt_LaeuftNachSiebenTagenAb()
    {
        var lastOnline = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var credential = CreateCredential(lastOnlineLoginUtc: lastOnline);

        Assert.True(credential.IsExpiredAt(lastOnline.AddDays(7)));
        Assert.True(credential.IsExpiredAt(lastOnline.AddDays(30)));
    }

    /// <summary>
    /// Ein abgelaufener Nachweis darf auch mit richtigem Passwort nicht mehr
    /// oeffnen. Die Frist pruefen die Dienste, <c>Matches</c> prueft nur das
    /// Passwort - dieser Test haelt die Arbeitsteilung fest.
    /// </summary>
    [Fact]
    public void Matches_PrueftDieFristNicht()
    {
        var credential = CreateCredential(
            lastOnlineLoginUtc: DateTime.UtcNow.AddDays(-30));

        Assert.True(credential.Matches("testbenutzer", "Geheim!2026"));
        Assert.True(credential.IsExpiredAt(DateTime.UtcNow));
    }
}
