using System.Globalization;
using System.Text;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Schlaegt anhand des Vornamens eine Anrede vor.
/// </summary>
/// <remarks>
/// Eine feste, kleine Liste gaengiger Vornamen statt einer Regel nach
/// Endungen: "Andrea", "Luca" oder "Kim" waeren mit Regeln falsch. Was nicht
/// eindeutig in der Liste steht, bekommt keinen Vorschlag - lieber keiner
/// als ein falscher, der unbemerkt beim Kunden landet.
///
/// Bei Doppelnamen zaehlt der erste Teil ("Hans-Peter", "Anna Lena").
/// Akzente und Umlaute werden vor dem Vergleich vereinheitlicht, sodass
/// "René", "Rene", "Jürgen" und "Juergen" gleich behandelt werden.
/// </remarks>
public static class SalutationGuesser
{
    private static readonly HashSet<string> MaleNames = new(StringComparer.Ordinal)
    {
        "aaron", "abdul", "achim", "adam", "adrian", "ahmed", "ahmet", "albert", "albrecht",
        "alessandro", "alexander", "alfons", "alfred", "ali", "alois", "amir", "andre", "andreas",
        "andrej", "angelo", "anton", "antonio", "armin", "arne", "arnold", "arthur", "artur",
        "axel", "bastian", "ben", "benedikt", "benjamin", "bernd", "bernhard", "bertram", "bjoern",
        "bodo", "boris", "bruno", "burkhard", "carl", "carlo", "carlos", "carsten", "christian",
        "christoph", "christopher", "claus", "clemens", "constantin", "cornelius", "daniel",
        "dariusz", "david", "dennis", "detlef", "dieter", "dietmar", "dietrich", "dirk", "dominik",
        "edgar", "eduard", "egon", "elias", "emanuel", "emil", "enrico", "eric", "erich", "erik",
        "ernst", "erwin", "eugen", "fabian", "falk", "felix", "ferdinand", "florian", "francesco",
        "frank", "franz", "frederik", "friedrich", "fritz", "gabriel", "georg", "gerald", "gerd",
        "gerhard", "gernot", "giovanni", "giuseppe", "gregor", "guenter", "guenther", "guido",
        "gunnar", "gustav", "hagen", "hans", "harald", "hartmut", "heiko", "heiner", "heinrich",
        "heinz", "helge", "helmut", "hendrik", "henning", "henrik", "herbert", "hermann", "holger",
        "horst", "hubert", "hugo", "ingo", "ivan", "jakob", "jan", "jannik", "jens", "joachim",
        "jochen", "johann", "johannes", "jonas", "jonathan", "josef", "juergen", "julian",
        "julius", "justus", "kai", "karl", "karsten", "kevin", "klaus", "konrad", "konstantin",
        "kurt", "lars", "laurenz", "leon", "leonard", "leonhard", "lorenz", "luca", "lucas",
        "ludwig", "luis", "lukas", "lutz", "manfred", "manuel", "marc", "marcel", "marco",
        "marcus", "mario", "marius", "mark", "markus", "martin", "marvin", "mathias", "matthias",
        "max", "maximilian", "mehmet", "michael", "miguel", "mike", "mirko", "moritz", "mustafa",
        "nico", "niklas", "nikolai", "nikolaus", "nils", "norbert", "olaf", "oliver", "oskar",
        "otto", "pascal", "patrick", "paul", "pawel", "peter", "philipp", "pierre", "rafael",
        "rainer", "ralf", "ralph", "raphael", "reinhard", "reinhold", "rene", "richard", "robert",
        "roberto", "roland", "rolf", "roman", "rudolf", "ruediger", "rupert", "samuel",
        "sebastian", "siegfried", "simon", "soeren", "stefan", "steffen", "stephan", "sven",
        "theo", "theodor", "thilo", "thomas", "thorsten", "tilo", "tim", "timo", "tobias", "tom",
        "torsten", "udo", "ulf", "ulrich", "uwe", "valentin", "victor", "viktor", "vincent",
        "volker", "walter", "werner", "wilhelm", "willi", "winfried", "wolfgang", "yannick",
        "yusuf"
    };

    private static readonly HashSet<string> FemaleNames = new(StringComparer.Ordinal)
    {
        "agnes", "alexandra", "alice", "alina", "amelie", "ana", "anastasia", "angela", "angelika",
        "anita", "anja", "anke", "anna", "annabell", "anne", "anneliese", "annette", "antje",
        "antonia", "astrid", "barbara", "beate", "bettina", "bianca", "birgit", "brigitte",
        "britta", "carina", "carla", "carmen", "carolin", "caroline", "charlotte", "christa",
        "christel", "christiane", "christina", "christine", "clara", "claudia", "cornelia",
        "dagmar", "daniela", "diana", "doris", "dorothea", "edith", "elena", "elfriede", "elisa",
        "elisabeth", "elke", "ella", "ellen", "elsa", "emilia", "emily", "emma", "erika", "esther",
        "eva", "evelyn", "fatma", "franziska", "frauke", "frederike", "friederike", "gabi",
        "gabriele", "gerda", "gertrud", "gisela", "gudrun", "hanna", "hannah", "heide", "heidi",
        "heike", "helen", "helena", "helene", "helga", "henrike", "hildegard", "ilse", "ina",
        "ines", "inga", "inge", "ingeborg", "ingrid", "irene", "iris", "isabel", "isabell",
        "isabella", "jana", "janina", "jasmin", "jennifer", "jessica", "johanna", "josefine",
        "judith", "julia", "juliane", "jutta", "karin", "karla", "karolina", "katarina",
        "katharina", "kathrin", "katja", "katrin", "kerstin", "kirsten", "klara", "korinna",
        "kristina", "larissa", "laura", "lea", "lena", "leonie", "lieselotte", "lilli", "lina",
        "linda", "lisa", "lotte", "luisa", "luise", "lydia", "magdalena", "maike", "mandy",
        "manuela", "mareike", "margarete", "margit", "margot", "maria", "marianne", "marie",
        "marina", "marion", "marlene", "marta", "martha", "martina", "meike", "melanie", "melina",
        "michaela", "miriam", "monika", "nadine", "nadja", "natalie", "natascha", "nicole", "nina",
        "nora", "olga", "paula", "petra", "pia", "rebecca", "regina", "renate", "rita", "ronja",
        "rosa", "rosemarie", "ruth", "sabine", "sabrina", "sandra", "sara", "sarah", "silke",
        "silvia", "sofia", "sonja", "sophia", "sophie", "stefanie", "stephanie", "susanne",
        "svenja", "svetlana", "tamara", "tanja", "tatjana", "teresa", "theresa", "tina", "ulla",
        "ulrike", "ursula", "ute", "valentina", "vanessa", "vera", "verena", "veronika",
        "viktoria", "waltraud", "wiebke", "yvonne", "zoe"
    };

    /// <summary>
    /// <see cref="Salutations.Male"/>, <see cref="Salutations.Female"/> oder
    /// <c>null</c>, wenn der Vorname keinen eindeutigen Schluss zulaesst.
    /// </summary>
    public static string? Guess(string? firstName)
    {
        var key = Normalize(firstName);

        if (key is null)
        {
            return null;
        }

        if (MaleNames.Contains(key))
        {
            return Salutations.Male;
        }

        return FemaleNames.Contains(key) ? Salutations.Female : null;
    }

    /// <summary>Erster Namensteil, klein, ohne Akzente, Umlaute ausgeschrieben.</summary>
    internal static string? Normalize(string? firstName)
    {
        if (string.IsNullOrWhiteSpace(firstName))
        {
            return null;
        }

        var first = firstName.Trim()
            .Split([' ', '-', '\u2010', '\u2011', '\u2013', '.', ','], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        // Ein einzelner Buchstabe ist eine Abkuerzung ("M. Beispiel").
        if (first is null || first.Length < 2)
        {
            return null;
        }

        var lower = first.ToLowerInvariant()
            .Replace("ä", "ae")
            .Replace("ö", "oe")
            .Replace("ü", "ue")
            .Replace("ß", "ss");

        var decomposed = lower.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
