using System.Net;
using System.Net.Sockets;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Tests;

/// <summary>
/// Sichert die Unterscheidung zwischen Netzproblem und Lead-Fehler ab.
/// </summary>
/// <remarks>
/// Die Regel sah frueher den Token der Ausnahme an statt den des Aufrufers.
/// Weil der HttpClient bei abgelaufener Frist seinen eigenen, bereits
/// abgebrochenen Token mitgibt, galt jede Zeitueberschreitung als Abbruch
/// durch den Benutzer - und damit nicht als Netzproblem. Folge im Betrieb:
/// Bei schlechtem Empfang lief jeder offene Lead einzeln in seine eigene
/// Frist, wurde als fehlgeschlagen vermerkt und mit einer Sperrzeit belegt,
/// statt den Lauf nach dem ersten Aussetzer zu beenden.
/// </remarks>
public sealed class SyncFailureTests
{
    [Fact]
    public void HttpRequestException_IstNetzproblem()
    {
        using var caller = new CancellationTokenSource();

        Assert.True(SyncFailure.IsConnectionFailure(
            new HttpRequestException("Namensaufloesung fehlgeschlagen"),
            caller.Token));
    }

    [Fact]
    public void TimeoutException_IstNetzproblem()
    {
        using var caller = new CancellationTokenSource();

        Assert.True(SyncFailure.IsConnectionFailure(
            new TimeoutException(),
            caller.Token));
    }

    /// <summary>
    /// Der Fall, an dem die alte Fassung scheiterte.
    /// </summary>
    [Fact]
    public void Zeitueberschreitung_MitFremdemAbgebrochenemToken_IstNetzproblem()
    {
        // So legt der HttpClient die Ausnahme an: eigener Token der Frist,
        // und der gilt als abgebrochen.
        using var frist = new CancellationTokenSource();
        frist.Cancel();

        var exception = new TaskCanceledException(
            "Die Anfrage wurde wegen der Frist abgebrochen.",
            new TimeoutException(),
            frist.Token);

        using var caller = new CancellationTokenSource();

        Assert.True(exception.CancellationToken.IsCancellationRequested);
        Assert.False(caller.IsCancellationRequested);
        Assert.True(SyncFailure.IsConnectionFailure(exception, caller.Token));
    }

    [Fact]
    public void Benutzerabbruch_IstKeinNetzproblem()
    {
        using var caller = new CancellationTokenSource();
        caller.Cancel();

        var exception = new TaskCanceledException(
            "Abgebrochen",
            innerException: null,
            caller.Token);

        Assert.False(SyncFailure.IsConnectionFailure(exception, caller.Token));
    }

    [Fact]
    public void Abbruch_ZaehltAuchDannNichtAlsNetzproblem_WennDieAusnahmeKeinenTokenTraegt()
    {
        using var caller = new CancellationTokenSource();
        caller.Cancel();

        Assert.False(SyncFailure.IsConnectionFailure(
            new OperationCanceledException(),
            caller.Token));
    }

    [Fact]
    public void FehlerAmLead_IstKeinNetzproblem()
    {
        using var caller = new CancellationTokenSource();

        Assert.False(SyncFailure.IsConnectionFailure(
            new InvalidOperationException("Ungültige Serverantwort."),
            caller.Token));
    }

    /// <summary>
    /// Nicht nachgebaut, sondern ausgeloest.
    /// </summary>
    /// <remarks>
    /// Die Tests darueber pruefen eine Annahme darueber, wie der HttpClient
    /// seine Ausnahme anlegt. Genau diese Annahme war beim letzten Mal falsch.
    /// Deshalb hier eine echte Frist gegen einen Zuhoerer auf der
    /// Rueckschleife, der die Verbindung annimmt und dann schweigt - ohne Netz
    /// und ohne fremden Rechner.
    /// </remarks>
    [Fact]
    public async Task EchteZeitueberschreitung_IstNetzproblem()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            // Annehmen und nicht antworten. Die Ausnahme beim Abraeumen des
            // Zuhoerers am Testende ist erwartet und ohne Bedeutung.
            _ = Task.Run(async () =>
            {
                try
                {
                    using var accepted = await listener.AcceptTcpClientAsync();
                    await Task.Delay(TimeSpan.FromSeconds(15));
                }
                catch
                {
                    // Testende.
                }
            });

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
            using var caller = new CancellationTokenSource();

            var exception = await Assert.ThrowsAnyAsync<Exception>(
                () => http.GetAsync($"http://127.0.0.1:{port}/", caller.Token));

            Assert.False(caller.IsCancellationRequested);
            Assert.True(SyncFailure.IsConnectionFailure(exception, caller.Token));
        }
        finally
        {
            listener.Stop();
        }
    }
}
