using System.Net;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.Tests.Fakes;

namespace MesseLeads.Mobile.Tests;

/// <summary>Wann eine 401 die Sitzung beendet - auch hinter dem IIS.</summary>
public sealed class SessionRejectionTests
{
    [Fact]
    public void Ablehnung_HinterIis_BeendetSitzung()
    {
        Assert.True(SessionRejection.EndsSession(FakeServer.SessionRejected()));
    }

    [Fact]
    public void Ablehnung_OhneIis_BeendetSitzung()
    {
        Assert.True(SessionRejection.EndsSession(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
    }

    [Fact]
    public void WindowsAnmeldungDesPortals_BeendetSitzungNicht()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ParseAdd("Negotiate");

        Assert.False(SessionRejection.EndsSession(response));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void AndereStatus_BeendenSitzungNicht(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Add(SessionRejection.SessionRejectionHeader, "invalid");

        Assert.False(SessionRejection.EndsSession(response));
    }
}
