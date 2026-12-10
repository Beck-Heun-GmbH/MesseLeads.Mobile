namespace MesseLeads.Mobile.Models;

/// <summary>
/// Ein Abschnitt der Zusammenfassung: Kontakt, Adresse oder ein Auswahlbereich.
/// </summary>
public sealed class LeadSummarySection
{
    public required string Title { get; init; }

    public required IReadOnlyList<LeadSummaryRow> Rows { get; init; }

    /// <summary>Der Schritt, auf den "Bearbeiten" springt.</summary>
    public required int StepIndex { get; init; }

    public required string EmptyText { get; init; }

    public required string EditText { get; init; }

    public bool HasRows => Rows.Count > 0;

    public bool IsEmpty => Rows.Count == 0;
}

/// <summary>
/// Eine Zeile der Zusammenfassung.
/// </summary>
/// <remarks>
/// Bei Kontaktfeldern ist <see cref="Label"/> die Feldbezeichnung und
/// <see cref="Value"/> der Inhalt. Bei Auswahlbereichen ist <see cref="Label"/>
/// der gewaehlte Eintrag und <see cref="Value"/> die gewaehlte Option oder der
/// eingegebene Text. Ist ein Eintrag nur angekreuzt, steht er als Wert mit
/// Haken da und die Beschriftung bleibt leer.
/// </remarks>
public sealed record LeadSummaryRow(string Label, string? Value)
{
    public bool HasLabel => !string.IsNullOrWhiteSpace(Label);

    public bool HasValue => !string.IsNullOrWhiteSpace(Value);
}
