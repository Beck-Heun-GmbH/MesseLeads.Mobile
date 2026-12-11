namespace MesseLeads.Mobile.Models;

/// <summary>
/// Die Kontaktfelder, die Erkennung, Code und Benutzer fuellen.
/// </summary>
/// <remarks>
/// Frueher stand die Liste dieser zwoelf Felder an sechs Stellen im Wizard,
/// jede mit eigener Regel, wann ein Wert uebernommen wird. Jetzt gibt es sie
/// einmal hier und die Regeln einmal in <see cref="ContactFieldMerger"/>.
/// Die Anrede gehoert nicht dazu: Keine Quelle liest sie von der Karte.
/// </remarks>
public sealed record ContactFields
{
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? Company { get; init; }
    public string? JobTitle { get; init; }
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public string? Mobile { get; init; }
    public string? Website { get; init; }
    public string? Street { get; init; }
    public string? ZipCode { get; init; }
    public string? City { get; init; }
    public string? Country { get; init; }

    /// <summary>Feldnamen in fester Reihenfolge - der, in der sie auf dem Formular stehen.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        nameof(FirstName), nameof(LastName), nameof(Company), nameof(JobTitle),
        nameof(Email), nameof(Phone), nameof(Mobile), nameof(Website),
        nameof(Street), nameof(ZipCode), nameof(City), nameof(Country)
    ];

    public string? Get(string name) => name switch
    {
        nameof(FirstName) => FirstName,
        nameof(LastName) => LastName,
        nameof(Company) => Company,
        nameof(JobTitle) => JobTitle,
        nameof(Email) => Email,
        nameof(Phone) => Phone,
        nameof(Mobile) => Mobile,
        nameof(Website) => Website,
        nameof(Street) => Street,
        nameof(ZipCode) => ZipCode,
        nameof(City) => City,
        nameof(Country) => Country,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
    };

    public ContactFields With(string name, string? value) => name switch
    {
        nameof(FirstName) => this with { FirstName = value },
        nameof(LastName) => this with { LastName = value },
        nameof(Company) => this with { Company = value },
        nameof(JobTitle) => this with { JobTitle = value },
        nameof(Email) => this with { Email = value },
        nameof(Phone) => this with { Phone = value },
        nameof(Mobile) => this with { Mobile = value },
        nameof(Website) => this with { Website = value },
        nameof(Street) => this with { Street = value },
        nameof(ZipCode) => this with { ZipCode = value },
        nameof(City) => this with { City = value },
        nameof(Country) => this with { Country = value },
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
    };

    /// <summary>Wie viele Felder einen Wert tragen.</summary>
    public int CountFilled() => Names.Count(name => !string.IsNullOrWhiteSpace(Get(name)));

    /// <summary>
    /// Ob noch ein Feld leer ist. Das Land zaehlt nicht: Es ist vorbelegt.
    /// </summary>
    public bool HasEmptyFieldBesidesCountry() =>
        Names.Where(name => name != nameof(Country)).Any(name => string.IsNullOrWhiteSpace(Get(name)));

    public static ContactFields From(QrContactData source) => new()
    {
        FirstName = source.FirstName,
        LastName = source.LastName,
        Company = source.Company,
        JobTitle = source.JobTitle,
        Email = source.Email,
        Phone = source.Phone,
        Mobile = source.Mobile,
        Website = source.Website,
        Street = source.Street,
        ZipCode = source.ZipCode,
        City = source.City,
        Country = source.Country
    };

    public static ContactFields From(BusinessCardAiResult source) => new()
    {
        FirstName = source.FirstName,
        LastName = source.LastName,
        Company = source.Company,
        JobTitle = source.JobTitle,
        Email = source.Email,
        Phone = source.Phone,
        Mobile = source.Mobile,
        Website = source.Website,
        Street = source.Street,
        ZipCode = source.ZipCode,
        City = source.City,
        Country = source.Country
    };

    public static ContactFields From(LocalLead source) => new()
    {
        FirstName = source.FirstName,
        LastName = source.LastName,
        Company = source.Company,
        JobTitle = source.JobTitle,
        Email = source.Email,
        Phone = source.Phone,
        Mobile = source.Mobile,
        Website = source.Website,
        Street = source.Street,
        ZipCode = source.ZipCode,
        City = source.City,
        Country = source.Country
    };

    public void ApplyTo(LocalLead target)
    {
        target.FirstName = FirstName;
        target.LastName = LastName;
        target.Company = Company;
        target.JobTitle = JobTitle;
        target.Email = Email;
        target.Phone = Phone;
        target.Mobile = Mobile;
        target.Website = Website;
        target.Street = Street;
        target.ZipCode = ZipCode;
        target.City = City;
        target.Country = Country;
    }
}
