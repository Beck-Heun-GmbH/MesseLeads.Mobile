using System.Globalization;
using System.Text;
using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Liest Kontaktdaten aus dem Rohtext eines QR-Codes. Unterstuetzt vCard 2.1,
/// 3.0 und 4.0 sowie MECARD, BIZCARD und einzelne URI-Codes (http, mailto,
/// tel). Die Auswertung laeuft vollstaendig auf dem Geraet.
/// </summary>
public sealed class VCardParserService
{
    public QrContactData Parse(string? rawContent)
    {
        if (string.IsNullOrWhiteSpace(rawContent))
        {
            return new QrContactData();
        }

        // Viele QR-Codes tragen UTF-8-Bytes ohne ECI-Kennzeichnung. Der Leser
        // dekodiert sie dann als ISO-8859-1 und liefert "MÃ¼ller" statt
        // "Müller". Das wird einmal fuer den gesamten Inhalt geradegezogen,
        // damit alle Felder konsistent bleiben.
        var content = RepairUtf8Mojibake(NormalizeLineEndings(rawContent)).Trim();

        var contact =
            TryParseMeCard(content) ??
            TryParseBizCard(content) ??
            TryParseVCard(content) ??
            TryParseSingleUri(content);

        return contact?.Build(rawContent) ?? new QrContactData { RawContent = rawContent };
    }

    // ----------------------------------------------------------------- vCard

    private static ContactBuilder? TryParseVCard(string content)
    {
        var builder = new ContactBuilder();
        var order = 0;
        var isVCard = false;
        var mappedAny = false;
        string? role = null;

        foreach (var line in UnfoldLines(content))
        {
            if (!TryParseProperty(line, out var property))
            {
                continue;
            }

            order++;

            switch (property.Name)
            {
                case "BEGIN" or "END" or "VERSION" or "PROFILE":
                    isVCard = true;
                    continue;

                case "N":
                {
                    var parts = SplitComponents(property.Value);
                    var lastName = GetPart(parts, 0);
                    var firstName = JoinNonEmpty(GetPart(parts, 1), GetPart(parts, 2));

                    if (lastName is not null || firstName is not null)
                    {
                        builder.LastName ??= lastName;
                        builder.FirstName ??= firstName;
                        mappedAny = true;
                    }

                    break;
                }

                case "FN":
                    builder.FormattedName ??= NullIfWhiteSpace(Unescape(property.Value));
                    mappedAny = true;
                    break;

                case "ORG":
                    builder.Company ??= FirstNonEmpty(SplitComponents(property.Value));
                    mappedAny = true;
                    break;

                case "TITLE":
                    builder.JobTitle ??= NullIfWhiteSpace(Unescape(property.Value));
                    mappedAny = true;
                    break;

                case "ROLE":
                    role ??= NullIfWhiteSpace(Unescape(property.Value));
                    mappedAny = true;
                    break;

                case "EMAIL":
                {
                    var email = NormalizeEmail(Unescape(property.Value));
                    if (email is not null)
                    {
                        builder.Emails.Add(
                            new Candidate<string>(email, ScoreParameters(property.Parameters), order));
                    }

                    mappedAny = true;
                    break;
                }

                case "TEL":
                {
                    var kind = ClassifyTelephone(property.Parameters);
                    var number = NormalizePhone(Unescape(property.Value));

                    // Faxnummern gehoeren nicht in das Telefonfeld. Frueher
                    // landete ein vorangestelltes TEL;FAX als Telefonnummer im
                    // Lead, weil nur auf CELL geprueft wurde.
                    if (number is not null && kind != TelephoneKind.Ignored)
                    {
                        var candidate = new Candidate<string>(
                            number,
                            ScoreParameters(property.Parameters),
                            order);

                        if (kind == TelephoneKind.Mobile)
                        {
                            builder.Mobiles.Add(candidate);
                        }
                        else
                        {
                            builder.Phones.Add(candidate);
                        }
                    }

                    mappedAny = true;
                    break;
                }

                case "URL":
                {
                    var website = NormalizeWebsite(Unescape(property.Value));
                    if (website is not null)
                    {
                        builder.Websites.Add(
                            new Candidate<string>(website, ScoreParameters(property.Parameters), order));
                    }

                    mappedAny = true;
                    break;
                }

                case "ADR":
                {
                    var parts = SplitComponents(property.Value);
                    var address = new PostalAddress(
                        GetPart(parts, 2) ?? GetPart(parts, 1),
                        GetPart(parts, 5),
                        GetPart(parts, 3),
                        GetPart(parts, 6));

                    if (address.HasValue)
                    {
                        builder.Addresses.Add(
                            new Candidate<PostalAddress>(
                                address,
                                ScoreParameters(property.Parameters),
                                order));
                    }

                    mappedAny = true;
                    break;
                }
            }
        }

        if (!isVCard && !mappedAny)
        {
            return null;
        }

        builder.JobTitle ??= role;
        return builder;
    }

    /// <summary>
    /// Fasst gefaltete Zeilen zusammen. Beruecksichtigt sowohl die Faltung nach
    /// RFC 6350 (Folgezeile beginnt mit Leerzeichen oder Tabulator) als auch den
    /// Soft Line Break von Quoted-Printable (Zeile endet auf "="), den vCard 2.1
    /// fuer lange Namen und Adressen benutzt.
    /// </summary>
    private static IReadOnlyList<string> UnfoldLines(string content)
    {
        var result = new List<string>();

        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.TrimEnd();

            if (result.Count > 0 && rawLine.Length > 0 && (rawLine[0] == ' ' || rawLine[0] == '\t'))
            {
                result[^1] += line.Length > 0 ? line[1..] : string.Empty;
                continue;
            }

            if (result.Count > 0 && EndsWithQuotedPrintableSoftBreak(result[^1]))
            {
                result[^1] = result[^1][..^1] + line.TrimStart();
                continue;
            }

            result.Add(line);
        }

        return result;
    }

    private static bool EndsWithQuotedPrintableSoftBreak(string line)
    {
        if (!line.EndsWith('='))
        {
            return false;
        }

        var separatorIndex = FindValueSeparator(line);
        return separatorIndex > 0 &&
               line[..separatorIndex].Contains("QUOTED-PRINTABLE", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseProperty(string line, out VCardProperty property)
    {
        property = null!;

        var separatorIndex = FindValueSeparator(line);
        if (separatorIndex <= 0)
        {
            return false;
        }

        var components = SplitUnquoted(line[..separatorIndex], ';');
        if (components.Count == 0)
        {
            return false;
        }

        var name = components[0].Trim();

        // Apple schreibt Gruppen vor den Eigenschaftsnamen ("item1.EMAIL").
        // Ohne das Abschneiden traf frueher kein einziger Fall zu und eine
        // vollstaendige vCard galt als "keine Kontaktdaten".
        var groupIndex = name.LastIndexOf('.');
        if (groupIndex >= 0)
        {
            name = name[(groupIndex + 1)..];
        }

        if (name.Length == 0)
        {
            return false;
        }

        var parameters = ParseParameters(components);

        property = new VCardProperty
        {
            Name = name.ToUpperInvariant(),
            Parameters = parameters,
            Value = DecodeValue(line[(separatorIndex + 1)..], parameters)
        };

        return true;
    }

    private static IReadOnlyList<Parameter> ParseParameters(IReadOnlyList<string> components)
    {
        var parameters = new List<Parameter>();

        for (var index = 1; index < components.Count; index++)
        {
            var component = components[index].Trim();
            if (component.Length == 0)
            {
                continue;
            }

            var equalsIndex = component.IndexOf('=');

            if (equalsIndex < 0)
            {
                // vCard 2.1 erlaubt die Kurzform ohne Parameternamen,
                // zum Beispiel "TEL;WORK;VOICE:" oder "N;QUOTED-PRINTABLE:".
                var bare = Unquote(component).ToUpperInvariant();
                parameters.Add(new Parameter(IsEncodingKeyword(bare) ? "ENCODING" : "TYPE", bare));
                continue;
            }

            var parameterName = component[..equalsIndex].Trim().ToUpperInvariant();

            // Android schreibt mehrere Typen als TYPE="work,voice". Erst die
            // Anfuehrungszeichen entfernen, dann an den Kommas trennen.
            var parameterValues = Unquote(component[(equalsIndex + 1)..].Trim());

            foreach (var value in parameterValues.Split(','))
            {
                var parameterValue = Unquote(value.Trim()).ToUpperInvariant();
                if (parameterValue.Length > 0)
                {
                    parameters.Add(new Parameter(parameterName, parameterValue));
                }
            }
        }

        return parameters;
    }

    // ------------------------------------------------------------ Dekodierung

    /// <summary>
    /// Loest ausschliesslich die deklarierte Kodierung auf. Maskierungen bleiben
    /// erhalten, damit erst nach dem Zerlegen an den Trennzeichen aufgeloest
    /// wird und ein maskiertes Semikolon kein Feld aufteilt.
    /// </summary>
    private static string DecodeValue(string rawValue, IReadOnlyList<Parameter> parameters)
    {
        var encoding = GetParameter(parameters, "ENCODING");

        // Base64 steht nur an PHOTO und LOGO. Die werden nicht ausgewertet, der
        // Rohwert wuerde beim Zerlegen aber stoeren.
        if (encoding is "B" or "BASE64")
        {
            return string.Empty;
        }

        if (!IsQuotedPrintable(encoding))
        {
            // Ohne Kodierungsangabe ist der Wert bereits Text. Frueher loeste
            // schon ein beliebiges "=" die Quoted-Printable-Dekodierung aus und
            // zerstoerte damit zum Beispiel URLs mit Query-Parametern.
            return rawValue.Trim();
        }

        return DecodeQuotedPrintable(
            rawValue.Trim(),
            ResolveEncoding(GetParameter(parameters, "CHARSET")));
    }

    private static string DecodeQuotedPrintable(string value, Encoding encoding)
    {
        var bytes = new List<byte>(value.Length);

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];

            if (character == '=' && index + 2 < value.Length &&
                byte.TryParse(
                    value.AsSpan(index + 1, 2),
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out var parsedByte))
            {
                bytes.Add(parsedByte);
                index += 2;
                continue;
            }

            if (character < 0x80)
            {
                bytes.Add((byte)character);
                continue;
            }

            bytes.AddRange(encoding.GetBytes(character.ToString()));
        }

        return encoding.GetString(bytes.ToArray());
    }

    /// <summary>
    /// Loest den CHARSET-Parameter auf. vCard 2.1 aus Outlook und vielen
    /// QR-Generatoren schickt ISO-8859-1; wurde das ignoriert und alles als
    /// UTF-8 gelesen, wurde aus "M=FCller" ein "M?ller".
    /// </summary>
    private static Encoding ResolveEncoding(string? charsetName)
    {
        if (string.IsNullOrWhiteSpace(charsetName))
        {
            return Encoding.UTF8;
        }

        var name = Unquote(charsetName.Trim()).ToUpperInvariant();

        return name switch
        {
            "UTF-8" or "UTF8" => Encoding.UTF8,

            // ASCII ist eine Teilmenge von UTF-8. UTF-8 verkraftet zusaetzlich
            // falsch deklarierte Umlaute, Encoding.ASCII wuerde sie verwerfen.
            "US-ASCII" or "ASCII" => Encoding.UTF8,

            "UTF-16" or "UNICODE" => Encoding.Unicode,

            // Windows-1252 ist eine Obermenge von ISO-8859-1 und in .NET ohne
            // Zusatzpaket nicht verfuegbar. Die Unterschiede liegen in 0x80-0x9F
            // und damit ausserhalb dessen, was in Kontaktdaten vorkommt.
            "ISO-8859-1" or "ISO8859-1" or "LATIN1" or "L1" or "WINDOWS-1252" or "CP1252"
                => Encoding.Latin1,

            _ => TryGetEncoding(name)
        };
    }

    private static Encoding TryGetEncoding(string name)
    {
        try
        {
            return Encoding.GetEncoding(name);
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
        catch (NotSupportedException)
        {
            return Encoding.UTF8;
        }
    }

    /// <summary>
    /// Repariert Text, dessen UTF-8-Bytes als ISO-8859-1 gelesen wurden
    /// ("MÃ¼ller"). Greift nur, wenn der gesamte Inhalt in den Bereich
    /// 0x00-0xFF faellt und sich streng als UTF-8 lesen laesst - sonst bleibt er
    /// unveraendert.
    /// </summary>
    private static string RepairUtf8Mojibake(string value)
    {
        var hasHighCharacter = false;

        foreach (var character in value)
        {
            if (character > 0xFF)
            {
                return value;
            }

            if (character >= 0x80)
            {
                hasHighCharacter = true;
            }
        }

        if (!hasHighCharacter)
        {
            return value;
        }

        var bytes = new byte[value.Length];
        for (var index = 0; index < value.Length; index++)
        {
            bytes[index] = (byte)value[index];
        }

        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return value;
        }
    }

    // ---------------------------------------------------------------- MECARD

    private static ContactBuilder? TryParseMeCard(string content)
    {
        if (!content.StartsWith("MECARD:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var builder = new ContactBuilder();
        var order = 0;

        foreach (var (key, rawValue) in ReadCompactEntries(content["MECARD:".Length..]))
        {
            order++;
            var value = Unescape(rawValue).Trim();

            switch (key)
            {
                case "N":
                    ApplyCompactName(builder, value, firstNameFirst: false);
                    break;

                case "ORG":
                    builder.Company ??= NullIfWhiteSpace(value);
                    break;

                case "TITLE":
                    builder.JobTitle ??= NullIfWhiteSpace(value);
                    break;

                case "EMAIL":
                    AddCandidate(builder.Emails, NormalizeEmail(value), order);
                    break;

                case "TEL":
                    // MECARD kennt keine Typangabe. Die erste Nummer gilt als
                    // Festnetz, eine zweite als Mobilnummer.
                    if (builder.Phones.Count == 0)
                    {
                        AddCandidate(builder.Phones, NormalizePhone(value), order);
                    }
                    else
                    {
                        AddCandidate(builder.Mobiles, NormalizePhone(value), order);
                    }

                    break;

                case "TEL-AV":
                    AddCandidate(builder.Mobiles, NormalizePhone(value), order);
                    break;

                case "URL":
                    AddCandidate(builder.Websites, NormalizeWebsite(value), order);
                    break;

                case "ADR":
                    AddAddress(builder, ParseCompactAddress(rawValue), order);
                    break;
            }
        }

        return builder;
    }

    // --------------------------------------------------------------- BIZCARD

    private static ContactBuilder? TryParseBizCard(string content)
    {
        if (!content.StartsWith("BIZCARD:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var builder = new ContactBuilder();
        var order = 0;

        foreach (var (key, rawValue) in ReadCompactEntries(content["BIZCARD:".Length..]))
        {
            order++;
            var value = Unescape(rawValue).Trim();

            switch (key)
            {
                case "N":
                    builder.FirstName ??= NullIfWhiteSpace(value);
                    break;

                case "X":
                    builder.LastName ??= NullIfWhiteSpace(value);
                    break;

                case "T":
                    builder.JobTitle ??= NullIfWhiteSpace(value);
                    break;

                case "C":
                    builder.Company ??= NullIfWhiteSpace(value);
                    break;

                case "A":
                    AddAddress(builder, ParseCompactAddress(rawValue), order);
                    break;

                case "B":
                    AddCandidate(builder.Phones, NormalizePhone(value), order);
                    break;

                case "M":
                    AddCandidate(builder.Mobiles, NormalizePhone(value), order);
                    break;

                case "E":
                    AddCandidate(builder.Emails, NormalizeEmail(value), order);
                    break;

                // "F" ist die Faxnummer und wird bewusst nicht uebernommen.
            }
        }

        return builder;
    }

    /// <summary>
    /// Zerlegt den einzeiligen Rumpf von MECARD und BIZCARD in Schluessel und
    /// Wert. Getrennt wird an nicht maskierten Semikola beziehungsweise am
    /// ersten nicht maskierten Doppelpunkt. Der Wert bleibt maskiert, damit die
    /// Adresse danach noch an ihren Kommas zerlegt werden kann.
    /// </summary>
    private static IEnumerable<(string Key, string RawValue)> ReadCompactEntries(string body)
    {
        foreach (var entry in SplitEscaped(body, ';'))
        {
            if (entry.Trim().Length == 0)
            {
                continue;
            }

            var separatorIndex = FindUnescaped(entry, ':');
            if (separatorIndex <= 0)
            {
                continue;
            }

            yield return (
                entry[..separatorIndex].Trim().ToUpperInvariant(),
                entry[(separatorIndex + 1)..]);
        }
    }

    private static void ApplyCompactName(ContactBuilder builder, string value, bool firstNameFirst)
    {
        var parts = value.Split(',', 2, StringSplitOptions.TrimEntries);

        if (parts.Length == 2)
        {
            builder.LastName ??= NullIfWhiteSpace(firstNameFirst ? parts[1] : parts[0]);
            builder.FirstName ??= NullIfWhiteSpace(firstNameFirst ? parts[0] : parts[1]);
            return;
        }

        builder.FormattedName ??= NullIfWhiteSpace(value);
    }

    /// <summary>
    /// MECARD und BIZCARD legen den Aufbau der Adresse nicht verbindlich fest.
    /// Bei sieben oder mehr Bestandteilen wird die Reihenfolge von vCard
    /// angenommen, sonst landet alles in der Strasse.
    /// </summary>
    private static PostalAddress ParseCompactAddress(string value)
    {
        var parts = SplitEscaped(value, ',')
            .Select(part => Unescape(part).Trim())
            .ToArray();

        if (parts.Length >= 7)
        {
            return new PostalAddress(
                GetPart(parts, 2) ?? GetPart(parts, 1),
                GetPart(parts, 5),
                GetPart(parts, 3),
                GetPart(parts, 6));
        }

        var street = string.Join(", ", parts.Where(part => part.Length > 0));
        return new PostalAddress(NullIfWhiteSpace(street), null, null, null);
    }

    // -------------------------------------------------------------- Einzel-URI

    /// <summary>
    /// Viele Messe-QR-Codes enthalten nur eine Adresse. Statt den Scan als
    /// unbrauchbar abzuweisen, wird sie in das passende Feld uebernommen.
    /// </summary>
    private static ContactBuilder? TryParseSingleUri(string content)
    {
        if (content.Contains('\n'))
        {
            return null;
        }

        var builder = new ContactBuilder();

        if (content.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            var email = NormalizeEmail(content);
            if (email is null)
            {
                return null;
            }

            builder.Emails.Add(new Candidate<string>(email, 0, 1));
            return builder;
        }

        if (content.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            var phone = NormalizePhone(content);
            if (phone is null)
            {
                return null;
            }

            builder.Phones.Add(new Candidate<string>(phone, 0, 1));
            return builder;
        }

        if (content.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            content.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            builder.Websites.Add(new Candidate<string>(content, 0, 1));
            return builder;
        }

        return null;
    }

    // -------------------------------------------------------------- Bewertung

    /// <summary>
    /// Gewichtet mehrfach vorhandene Nummern, Adressen und Mailadressen.
    /// Bevorzugt wird, was als PREF markiert ist, danach die Geschaeftsangabe.
    /// </summary>
    private static int ScoreParameters(IReadOnlyList<Parameter> parameters)
    {
        var score = 0;

        foreach (var parameter in parameters)
        {
            if (parameter.Name == "PREF")
            {
                // vCard 4.0 zaehlt aufsteigend: PREF=1 ist die hoechste Stufe.
                var hasLevel = int.TryParse(
                    parameter.Value,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var level);

                score += hasLevel && level > 0 ? Math.Max(1, 11 - level) * 10 : 100;
                continue;
            }

            if (parameter.Name != "TYPE")
            {
                continue;
            }

            score += parameter.Value switch
            {
                "PREF" => 100,
                "WORK" => 20,
                "HOME" => 5,
                _ => 0
            };
        }

        return score;
    }

    private static TelephoneKind ClassifyTelephone(IReadOnlyList<Parameter> parameters)
    {
        if (HasType(parameters, "FAX") || HasType(parameters, "PAGER"))
        {
            return TelephoneKind.Ignored;
        }

        return HasType(parameters, "CELL") || HasType(parameters, "MOBILE")
            ? TelephoneKind.Mobile
            : TelephoneKind.Fixed;
    }

    private static bool HasType(IReadOnlyList<Parameter> parameters, string type) =>
        parameters.Any(parameter => parameter.Name == "TYPE" && parameter.Value == type);

    private static string? GetParameter(IReadOnlyList<Parameter> parameters, string name) =>
        parameters.FirstOrDefault(parameter => parameter.Name == name).Value;

    private static bool IsQuotedPrintable(string? encoding) =>
        string.Equals(encoding, "QUOTED-PRINTABLE", StringComparison.OrdinalIgnoreCase);

    private static bool IsEncodingKeyword(string value) =>
        value is "QUOTED-PRINTABLE" or "BASE64" or "B" or "7BIT" or "8BIT";

    private static T? PickBest<T>(List<Candidate<T>> candidates) =>
        candidates.Count == 0
            ? default
            : candidates
                .OrderByDescending(candidate => candidate.Score)
                .ThenBy(candidate => candidate.Order)
                .First()
                .Value;

    private static void AddCandidate<T>(List<Candidate<T>> candidates, T? value, int order)
        where T : class
    {
        if (value is not null)
        {
            candidates.Add(new Candidate<T>(value, 0, order));
        }
    }

    private static void AddAddress(ContactBuilder builder, PostalAddress address, int order)
    {
        if (address.HasValue)
        {
            builder.Addresses.Add(new Candidate<PostalAddress>(address, 0, order));
        }
    }

    // ---------------------------------------------------------- Zeichenarbeit

    private static string NormalizeLineEndings(string value) =>
        value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static int FindValueSeparator(string line) => FindUnquoted(line, ':');

    private static int FindUnquoted(string value, char target)
    {
        var inQuotes = false;

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];

            if (character == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (character == target && !inQuotes)
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindUnescaped(string value, char target)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] == '\\')
            {
                index++;
                continue;
            }

            if (value[index] == target)
            {
                return index;
            }
        }

        return -1;
    }

    private static IReadOnlyList<string> SplitUnquoted(string value, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        foreach (var character in value)
        {
            if (character == '"')
            {
                inQuotes = !inQuotes;
                current.Append(character);
                continue;
            }

            if (character == separator && !inQuotes)
            {
                parts.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(character);
        }

        parts.Add(current.ToString());
        return parts;
    }

    /// <summary>
    /// Trennt an nicht maskierten Trennzeichen und laesst die Maskierungen
    /// stehen. Sie werden erst von <see cref="Unescape"/> aufgeloest, damit ein
    /// maskiertes Semikolon kein zusaetzliches Feld erzeugt.
    /// </summary>
    private static string[] SplitEscaped(string value, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];

            if (character == '\\' && index + 1 < value.Length)
            {
                current.Append(character).Append(value[index + 1]);
                index++;
                continue;
            }

            if (character == separator)
            {
                parts.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(character);
        }

        parts.Add(current.ToString());
        return parts.ToArray();
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\', StringComparison.Ordinal))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];

            if (character != '\\' || index + 1 >= value.Length)
            {
                builder.Append(character);
                continue;
            }

            var next = value[index + 1];
            index++;

            builder.Append(next switch
            {
                'n' or 'N' => "\n",
                _ => next.ToString()
            });
        }

        return builder.ToString();
    }

    private static string[] SplitComponents(string value) =>
        SplitEscaped(value, ';').Select(JoinMultiValue).ToArray();

    private static string JoinMultiValue(string component) =>
        string.Join(
            ' ',
            SplitEscaped(component, ',')
                .Select(part => Unescape(part).Trim())
                .Where(part => part.Length > 0));

    private static string Unquote(string value) =>
        value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;

    // -------------------------------------------------------- Feldaufbereitung

    private static string? NormalizeEmail(string? value)
    {
        var trimmed = NullIfWhiteSpace(value);
        if (trimmed is null)
        {
            return null;
        }

        if (trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["mailto:".Length..];
        }

        // vCard 4.0 haengt Parameter an die URI an.
        var queryIndex = trimmed.IndexOf('?');
        if (queryIndex >= 0)
        {
            trimmed = trimmed[..queryIndex];
        }

        return NullIfWhiteSpace(trimmed);
    }

    private static string? NormalizePhone(string? value)
    {
        var trimmed = NullIfWhiteSpace(value);
        if (trimmed is null)
        {
            return null;
        }

        // vCard 4.0 schreibt die Nummer als URI: TEL;VALUE=uri:tel:+49...
        if (trimmed.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["tel:".Length..];
        }

        var contextIndex = trimmed.IndexOf(";phone-context=", StringComparison.OrdinalIgnoreCase);
        if (contextIndex >= 0)
        {
            trimmed = trimmed[..contextIndex];
        }

        return NullIfWhiteSpace(trimmed.Replace(' ', ' '));
    }

    private static string? NormalizeWebsite(string? value)
    {
        var trimmed = NullIfWhiteSpace(value);
        if (trimmed is null)
        {
            return null;
        }

        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            return trimmed;
        }

        return trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)
            ? null
            : $"https://{trimmed}";
    }

    /// <summary>
    /// Zerlegt den Anzeigenamen, wenn die vCard kein strukturiertes N mitbringt.
    /// Beruecksichtigt die Schreibweise "Nachname, Vorname" und entfernt
    /// vorangestellte Anreden und Titel.
    /// </summary>
    private static (string? FirstName, string? LastName) SplitFormattedName(string formattedName)
    {
        var value = formattedName.Trim();

        var commaIndex = value.IndexOf(',');
        if (commaIndex > 0)
        {
            return (
                NullIfWhiteSpace(StripHonorifics(value[(commaIndex + 1)..])),
                NullIfWhiteSpace(StripHonorifics(value[..commaIndex])));
        }

        var parts = StripHonorifics(value)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return parts.Length switch
        {
            0 => (null, null),
            1 => (parts[0], null),
            _ => (string.Join(' ', parts[..^1]), parts[^1])
        };
    }

    private static readonly string[] Honorifics =
    [
        "DR.", "DR", "PROF.", "PROF", "DIPL.-ING.", "DIPL.-KFM.", "ING.",
        "HERR", "FRAU", "MR.", "MRS.", "MS."
    ];

    private static string StripHonorifics(string value)
    {
        var result = value.Trim();

        while (true)
        {
            var spaceIndex = result.IndexOf(' ');
            if (spaceIndex <= 0)
            {
                return result;
            }

            if (!Honorifics.Contains(result[..spaceIndex].ToUpperInvariant()))
            {
                return result;
            }

            result = result[(spaceIndex + 1)..].TrimStart();
        }
    }

    private static string? GetPart(IReadOnlyList<string> parts, int index) =>
        index < parts.Count ? NullIfWhiteSpace(parts[index]) : null;

    private static string? FirstNonEmpty(IEnumerable<string> values) =>
        values.Select(NullIfWhiteSpace).FirstOrDefault(value => value is not null);

    private static string? JoinNonEmpty(params string?[] values)
    {
        var result = string.Join(' ', values.Where(value => !string.IsNullOrWhiteSpace(value)));
        return NullIfWhiteSpace(result);
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // --------------------------------------------------------------- Bausteine

    private enum TelephoneKind
    {
        Fixed,
        Mobile,
        Ignored
    }

    private readonly record struct Parameter(string Name, string Value);

    private readonly record struct Candidate<T>(T Value, int Score, int Order);

    private readonly record struct PostalAddress(
        string? Street,
        string? ZipCode,
        string? City,
        string? Country)
    {
        public bool HasValue =>
            Street is not null || ZipCode is not null || City is not null || Country is not null;
    }

    private sealed class VCardProperty
    {
        public required string Name { get; init; }
        public required IReadOnlyList<Parameter> Parameters { get; init; }
        public required string Value { get; init; }
    }

    private sealed class ContactBuilder
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? FormattedName { get; set; }
        public string? Company { get; set; }
        public string? JobTitle { get; set; }

        public List<Candidate<string>> Emails { get; } = [];
        public List<Candidate<string>> Phones { get; } = [];
        public List<Candidate<string>> Mobiles { get; } = [];
        public List<Candidate<string>> Websites { get; } = [];
        public List<Candidate<PostalAddress>> Addresses { get; } = [];

        public QrContactData Build(string rawContent)
        {
            var firstName = FirstName;
            var lastName = LastName;

            if (string.IsNullOrWhiteSpace(firstName) &&
                string.IsNullOrWhiteSpace(lastName) &&
                !string.IsNullOrWhiteSpace(FormattedName))
            {
                (firstName, lastName) = SplitFormattedName(FormattedName);
            }

            var mobile = PickBest(Mobiles);

            // Eine Adresse wird als Ganzes uebernommen, damit nicht die Strasse
            // der Privatanschrift neben dem Ort der Firmenanschrift steht.
            var address = PickBest(Addresses);

            return new QrContactData
            {
                RawContent = rawContent,
                FirstName = NullIfWhiteSpace(firstName),
                LastName = NullIfWhiteSpace(lastName),
                Company = NullIfWhiteSpace(Company),
                JobTitle = NullIfWhiteSpace(JobTitle),
                Email = PickBest(Emails),
                Phone = PickBest(Phones) ?? mobile,
                Mobile = mobile,
                Website = PickBest(Websites),
                Street = address.Street,
                ZipCode = address.ZipCode,
                City = address.City,
                Country = address.Country
            };
        }
    }
}
