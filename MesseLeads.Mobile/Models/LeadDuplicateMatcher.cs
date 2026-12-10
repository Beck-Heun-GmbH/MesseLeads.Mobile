namespace MesseLeads.Mobile.Models;

/// <summary>
/// Sucht unter den Leads auf dem Geraet einen, der dieselbe Person sein duerfte.
/// </summary>
/// <remarks>
/// Gleich ist, wer dieselbe E-Mail-Adresse hat, oder denselben Vor- und
/// Nachnamen bei derselben Firma. Gross- und Kleinschreibung, Leerzeichen und
/// Satzzeichen zaehlen nicht - "Muster GmbH" und "muster gmbh." sind eins.
/// Nur der Name allein reicht nicht, der ist zu oft doppelt.
/// </remarks>
public static class LeadDuplicateMatcher
{
    public static LeadDuplicateMatch? Find(
        Guid currentLocalId,
        string? email,
        string? firstName,
        string? lastName,
        string? company,
        IEnumerable<LocalLead> candidates)
    {
        var emailKey = NormalizeEmail(email);
        var nameKey = NameKey(firstName, lastName, company);

        if (emailKey is null && nameKey is null)
        {
            return null;
        }

        LeadDuplicateMatch? nameMatch = null;

        foreach (var lead in candidates)
        {
            if (lead.LocalId == currentLocalId)
            {
                continue;
            }

            if (emailKey is not null && emailKey == NormalizeEmail(lead.Email))
            {
                return new LeadDuplicateMatch(lead, LeadDuplicateReason.Email);
            }

            if (nameMatch is null && nameKey is not null &&
                nameKey == NameKey(lead.FirstName, lead.LastName, lead.Company))
            {
                nameMatch = new LeadDuplicateMatch(lead, LeadDuplicateReason.NameAndCompany);
            }
        }

        return nameMatch;
    }

    private static string? NormalizeEmail(string? email)
    {
        var text = email?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(text) || !text.Contains('@') ? null : text;
    }

    private static string? NameKey(string? firstName, string? lastName, string? company)
    {
        var first = Simplify(firstName);
        var last = Simplify(lastName);
        var firm = Simplify(company);

        return first.Length == 0 || last.Length == 0 || firm.Length == 0
            ? null
            : $"{first}|{last}|{firm}";
    }

    private static string Simplify(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? ""
            : new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

public enum LeadDuplicateReason
{
    Email,
    NameAndCompany
}

public sealed record LeadDuplicateMatch(LocalLead Lead, LeadDuplicateReason Reason);
