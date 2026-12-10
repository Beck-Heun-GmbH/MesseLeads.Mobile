namespace MesseLeads.Mobile.Models;

/// <summary>
/// Wie neue Werte in die Kontaktfelder kommen.
/// </summary>
public enum ContactMergeMode
{
    /// <summary>
    /// Jeder gefundene Wert ersetzt den alten. Fuer den QR-Code: Er ist
    /// strukturiert und wird bewusst gescannt, ein neuer Scan meint den neuen
    /// Kontakt.
    /// </summary>
    Overwrite,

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
    /// </summary>
    Analysis
}

/// <summary>
/// Ergebnis einer Uebernahme: die neuen Felder und wie viele sich geaendert haben.
/// </summary>
public sealed record ContactMergeResult(ContactFields Fields, int Changed);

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
    public static ContactMergeResult Merge(
        ContactFields current,
        ContactFields incoming,
        ContactMergeMode mode,
        IDictionary<string, string>? analysisValues = null)
    {
        if (mode == ContactMergeMode.Analysis && analysisValues is null)
        {
            throw new ArgumentNullException(nameof(analysisValues));
        }

        var result = current;
        var changed = 0;

        foreach (var name in ContactFields.Names)
        {
            var value = incoming.Get(name);

            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var existing = current.Get(name);
            var isEmpty = string.IsNullOrWhiteSpace(existing);

            var take = mode switch
            {
                ContactMergeMode.Overwrite => true,
                ContactMergeMode.FillEmpty => isEmpty,
                ContactMergeMode.Analysis => isEmpty ||
                    (analysisValues!.TryGetValue(name, out var previous) &&
                     string.Equals(previous, existing, StringComparison.Ordinal)),
                _ => false
            };

            if (!take)
            {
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

            result = result.With(name, value);
        }

        return new ContactMergeResult(result, changed);
    }
}
