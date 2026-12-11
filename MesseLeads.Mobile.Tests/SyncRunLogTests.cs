using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Was im Synchronisationsverlauf landet - und wie die beteiligten Leads am
/// Eintrag haengen.
/// </summary>
public sealed class SyncRunLogTests
{
    [Fact]
    public void Leerlauf_KommtNichtInDenVerlauf()
    {
        Assert.False(SyncRunLog.ShouldRecord(
            success: true,
            leadSynced: 0,
            imageSynced: 0,
            leadFailed: 0,
            imageFailed: 0));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void UebertragenerLauf_KommtInDenVerlauf(int leadSynced, int imageSynced)
    {
        Assert.True(SyncRunLog.ShouldRecord(
            success: true,
            leadSynced: leadSynced,
            imageSynced: imageSynced,
            leadFailed: 0,
            imageFailed: 0));
    }

    [Fact]
    public void GescheiterterLauf_KommtAuchOhneUebertragungInDenVerlauf()
    {
        // Ein Funkloch oder eine abgelaufene Anmeldung uebertraegt nichts -
        // und ist genau der Eintrag, den man spaeter sucht.
        Assert.True(SyncRunLog.ShouldRecord(
            success: false,
            leadSynced: 0,
            imageSynced: 0,
            leadFailed: 0,
            imageFailed: 0));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void EinzelneFehler_KommenInDenVerlauf(int leadFailed, int imageFailed)
    {
        // Der Lauf gilt bei Einzelfehlern nicht zwingend als gescheitert,
        // sichtbar bleiben muessen sie trotzdem.
        Assert.True(SyncRunLog.ShouldRecord(
            success: true,
            leadSynced: 0,
            imageSynced: 0,
            leadFailed: leadFailed,
            imageFailed: imageFailed));
    }

    [Fact]
    public void LeadKennungen_UeberstehenDenWegDurchDieDatenbank()
    {
        var erste = Guid.NewGuid();
        var zweite = Guid.NewGuid();

        var gespeichert = SyncRunLog.FormatLeadIds([erste, zweite]);

        Assert.Equal(new[] { erste, zweite }, SyncRunLog.ParseLeadIds(gespeichert));
    }

    [Fact]
    public void LeadKennungen_StehenNurEinmalDrin()
    {
        var id = Guid.NewGuid();

        Assert.Equal(new[] { id }, SyncRunLog.ParseLeadIds(SyncRunLog.FormatLeadIds([id, id])));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("kein-guid")]
    public void AlteEintraege_FuehrenNirgendwohin(string? gespeichert)
    {
        // Eintraege aus der Zeit vor dem Feld haben keinen Wert, und ein
        // unlesbarer Wert darf die Liste nicht zerlegen.
        Assert.Empty(SyncRunLog.ParseLeadIds(gespeichert));
    }

    [Fact]
    public void LeereListe_ErgibtLeerenWert()
    {
        Assert.Equal("", SyncRunLog.FormatLeadIds([]));
    }
}
