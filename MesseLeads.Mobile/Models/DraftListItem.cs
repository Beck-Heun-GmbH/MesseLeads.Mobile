namespace MesseLeads.Mobile.Models;

public sealed class DraftListItem
{
    public Guid LocalId { get; set; }

    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    public string StatusText { get; set; } = "";

    public string UpdatedText { get; set; } = "";

    /// <summary>
    /// Fehler des letzten Upload-Versuchs.
    /// </summary>
    /// <remarks>
    /// <c>LocalLead.LastSyncError</c> wurde schon immer gefuellt und nirgends
    /// angezeigt. Ein Lead, der seit Stunden an derselben Serverantwort
    /// scheitert, sah damit aus wie jeder andere Entwurf.
    /// </remarks>
    public string ErrorText { get; set; } = "";

    public bool HasError { get; set; }

    /// <summary>
    /// Ob sich ein erneuter Upload ueberhaupt lohnt - ein unfertiger Entwurf
    /// wird vom Synchronisationslauf gar nicht erst angefasst.
    /// </summary>
    public bool CanRetry { get; set; }

    /// <summary>Der Wizard wurde nie bis zum Ende durchlaufen.</summary>
    public bool IsUnfinished { get; set; }

    /// <summary>Pfad des Visitenkartenfotos, falls eines auf dem Geraet liegt.</summary>
    public string? ImagePath { get; set; }

    public bool HasImage { get; set; }

    public bool IsComplete { get; set; }

    /// <summary>"Vollständig" oder was dafuer noch fehlt.</summary>
    public string CompletenessText { get; set; } = "";

    /// <summary>
    /// Alle durchsuchbaren Felder in Kleinschreibung, einmal vorbereitet.
    /// </summary>
    /// <remarks>
    /// Die Suche laeuft bei jedem Tastendruck ueber die ganze Liste. Die
    /// Felder dabei jedes Mal neu zusammenzusetzen und kleinzuschreiben,
    /// macht sich bei ein paar Dutzend Entwuerfen schon bemerkbar.
    /// </remarks>
    public string SearchIndex { get; set; } = "";

    public bool Matches(string lowerTerm)
    {
        return SearchIndex.Contains(lowerTerm, StringComparison.Ordinal);
    }
}
