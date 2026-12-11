namespace MesseLeads.Mobile.Models;

/// <summary>
/// Wie neue Werte in die Kontaktfelder kommen.
/// </summary>
public enum ContactMergeMode
{
    /// <summary>
    /// Fuer den QR-Code: Leere und nur vorbelegte Felder werden gefuellt.
    /// Weicht ein Wert von einem eingetragenen ab, wird er als Konflikt
    /// gemeldet, statt ihn still zu ersetzen - ein zweiter Scan soll nicht
    /// unbemerkt ueberschreiben, was schon dastand.
    /// </summary>
    Code,

    /// <summary>
    /// Nur leere Felder werden gefuellt. Fuer die Rueckseite: Sie ist die
    /// unsicherere Quelle und soll nichts ersetzen, was die Vorderseite schon
    /// lieferte oder der Benutzer eingab.
    /// </summary>
    FillEmpty,

    /// <summary>
    /// Leere Felder werden gefuellt, und ein Feld, das eine fruehere
    /// Auswertung gefuellt hat und das seitdem unveraendert ist, wird ersetzt.
    /// Fuer die Auswertung der Vorderseite: Eine erneute Auswertung darf ihr
    /// eigenes Ergebnis verbessern, aber nichts, was der Benutzer angefasst hat.
    /// Was sie deshalb nicht uebernimmt, meldet sie als Konflikt.
    /// </summary>
    Analysis
}

/// <summary>
/// Ergebnis einer Uebernahme: die neuen Felder, wie viele sich geaendert
/// haben, welche Felder den neuen Wert bekamen und wo der Benutzer
/// entscheiden muss.
/// </summary>
public sealed record ContactMergeResult(
    ContactFields Fields,
    int Changed,
    IReadOnlyList<string> Taken,
    IReadOnlyList<ContactFieldConflict> Conflicts);

/// <summary>
/// Die eine Stelle, an der entschieden wird, ob ein erkannter Wert ein Feld fuellt.
/// </summary>
/// <remarks>
/// Ein Wert aus Leerzeichen gilt in jeder Betriebsart als "nichts gefunden"
/// und ueberschreibt nie etwas.
/// </remarks>
public static class ContactFieldMerger
{
    /// <param name="analysisValues">
    /// Nur fuer <see cref="ContactMergeMode.Analysis"/>: was die bisherigen
    /// Auswertungen in welches Feld geschrieben haben. Wird fortgeschrieben.
    /// </param>
    /// <param name="placeholders">
    /// Felder, die nur einen vorbelegten Wert tragen, etwa das Land. Der Code
    /// darf sie ersetzen, ohne zu fragen; die anderen Betriebsarten behandeln
    /// sie wie bisher als gefuellt, melden dort aber keinen Konflikt.
    /// </param>
    /// <param name="incomingSource">Herkunft der neuen Werte, fuer die Konflikte.</param>
    public static ContactMergeResult Merge(
        ContactFields current,
        ContactFields incoming,
        ContactMergeMode mode,
        IDictionary<string, string>? analysisValues = null,
        IReadOnlySet<string>? placeholders = null,
        ContactFieldSource incomingSource = ContactFieldSource.None)
    {
        if (mode == ContactMergeMode.Analysis && analysisValues is null)
        {
            throw new ArgumentNullException(nameof(analysisValues));
        }

        var result = current;
        var changed = 0;
        var taken = new List<string>();
        var conflicts = new List<ContactFieldConflict>();

        foreach (var name in ContactFields.Names)
        {
            var value = incoming.Get(name);

            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var existing = current.Get(name);
            var isEmpty = string.IsNullOrWhiteSpace(existing);
            var isPlaceholder = !isEmpty && placeholders?.Contains(name) == true;

            var take = mode switch
            {
                ContactMergeMode.Code => isEmpty || isPlaceholder ||
                    string.Equals(existing, value, StringComparison.Ordinal),
                ContactMergeMode.FillEmpty => isEmpty,
                ContactMergeMode.Analysis => isEmpty ||
                    (analysisValues!.TryGetValue(name, out var previous) &&
                     string.Equals(previous, existing, StringComparison.Ordinal)),
                _ => false
            };

            if (!take)
            {
                if (mode != ContactMergeMode.FillEmpty &&
                    !isPlaceholder &&
                    !ContactValueComparer.AreEquivalent(name, existing, value))
                {
                    conflicts.Add(new ContactFieldConflict(name, existing!.Trim(), value.Trim(), incomingSource));
                }

                continue;
            }

            if (mode == ContactMergeMode.Analysis)
            {
                analysisValues![name] = value;
            }

            if (!string.Equals(existing, value, StringComparison.Ordinal))
            {
                changed++;
            }

            taken.Add(name);
            result = result.With(name, value);
        }

        return new ContactMergeResult(result, changed, taken, conflicts);
    }
}
