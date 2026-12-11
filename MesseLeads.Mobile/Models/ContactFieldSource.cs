using System.Text.Json;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Woher der Wert eines Kontaktfelds stammt.
/// </summary>
public enum ContactFieldSource
{
    /// <summary>Leer oder nur vorbelegt, etwa das Land.</summary>
    None = 0,

    /// <summary>Vom Benutzer eingegeben oder geaendert.</summary>
    Manual = 1,

    /// <summary>Aus einem QR-Code, auf dem Ausweis oder auf der Kartenrueckseite.</summary>
    Code = 2,

    /// <summary>Aus dem gelesenen Text der Kartenvorderseite.</summary>
    CardText = 3,

    /// <summary>Aus dem gelesenen Text der Kartenrueckseite.</summary>
    BackText = 4
}

/// <summary>
/// Die Herkunft aller Kontaktfelder eines Leads. Unveraenderlich.
/// </summary>
/// <remarks>
/// Liegt als JSON am Lead, damit ein Entwurf nach dem Wiederoeffnen noch
/// zeigt, welche Angaben gelesen und welche getippt wurden. Zum Server geht
/// sie nicht.
/// </remarks>
public sealed class ContactFieldSources
{
    public static ContactFieldSources Empty { get; } = new(new Dictionary<string, ContactFieldSource>());

    private readonly IReadOnlyDictionary<string, ContactFieldSource> _sources;

    private ContactFieldSources(IReadOnlyDictionary<string, ContactFieldSource> sources)
    {
        _sources = sources;
    }

    public ContactFieldSource Get(string field) =>
        _sources.TryGetValue(field, out var source) ? source : ContactFieldSource.None;

    public ContactFieldSources With(string field, ContactFieldSource source)
    {
        if (Get(field) == source)
        {
            return this;
        }

        var copy = new Dictionary<string, ContactFieldSource>(_sources);

        if (source == ContactFieldSource.None)
        {
            copy.Remove(field);
        }
        else
        {
            copy[field] = source;
        }

        return new ContactFieldSources(copy);
    }

    /// <summary>Ob irgendein Feld aus einer Erkennung stammt.</summary>
    public bool HasRecognizedField =>
        _sources.Values.Any(x => x is not (ContactFieldSource.None or ContactFieldSource.Manual));

    public string Serialize() =>
        JsonSerializer.Serialize(_sources.ToDictionary(x => x.Key, x => x.Value.ToString()));

    /// <summary>
    /// Liest gespeicherte Herkunftsangaben. Was sich nicht lesen laesst, gilt
    /// als unbekannt - das kostet nur die Markierung, nie einen Wert.
    /// </summary>
    public static ContactFieldSources Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            var parsed = new Dictionary<string, ContactFieldSource>();

            foreach (var (field, value) in raw ?? [])
            {
                if (ContactFields.Names.Contains(field) &&
                    Enum.TryParse<ContactFieldSource>(value, out var source) &&
                    source != ContactFieldSource.None)
                {
                    parsed[field] = source;
                }
            }

            return new ContactFieldSources(parsed);
        }
        catch (JsonException)
        {
            return Empty;
        }
    }
}

/// <summary>
/// Ein erkannter Wert, der von einem schon eingetragenen abweicht. Der
/// Benutzer entscheidet, welcher bleibt.
/// </summary>
public sealed record ContactFieldConflict(
    string Field,
    string Current,
    string Incoming,
    ContactFieldSource IncomingSource);
