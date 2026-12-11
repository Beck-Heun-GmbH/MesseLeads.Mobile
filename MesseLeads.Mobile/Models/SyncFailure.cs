namespace MesseLeads.Mobile.Models;

/// <summary>
/// Unterscheidet ein Netzproblem von einem Fehler am einzelnen Lead.
/// </summary>
/// <remarks>
/// Steht hier und nicht im Synchronisationsdienst, damit die Regel geprueft
/// werden kann: Der Dienst greift auf Plattformdienste zu und laesst sich im
/// Testprojekt nicht uebersetzen. Genau an dieser Unterscheidung hing aber ein
/// Fehler, der im Betrieb teuer war - sie gehoert unter Beobachtung.
///
/// Die abgelaufene Frist des <see cref="HttpClient"/> kommt als
/// <see cref="TaskCanceledException"/> an, und zwar mit einem Token, der sich
/// als abgebrochen meldet. Das ist jedoch der interne Token der Frist, nicht
/// der des Aufrufers. Wer ihn befragt, haelt jede Zeitueberschreitung
/// faelschlich fuer einen Abbruch durch den Benutzer: Statt den Lauf zu
/// beenden, bekommt dann jeder offene Lead der Reihe nach seine eigene Frist
/// abgewartet, einen Fehlervermerk angehaengt und eine Sperrzeit gesetzt.
///
/// Entscheidend ist allein der Token des Aufrufers. Hat der nicht
/// abgebrochen, war es die Frist - also ein Netzproblem. Hat er abgebrochen,
/// faengt ihn an jeder Fangstelle die eigene Klausel fuer
/// <see cref="OperationCanceledException"/> ab.
/// </remarks>
public static class SyncFailure
{
    public static bool IsConnectionFailure(
        Exception exception,
        CancellationToken callerToken)
    {
        return exception switch
        {
            HttpRequestException => true,
            TimeoutException => true,
            OperationCanceledException => !callerToken.IsCancellationRequested,
            _ => false
        };
    }
}
