namespace MesseLeads.Mobile.Localization;

/// <summary>
/// Rueckfallwoerterbuch fuer Stammdaten ohne gepflegte englische Fassung.
/// Inhaltsgleich mit dem Woerterbuch im Self-Service-Portal, damit Portal und
/// App dieselben Standardeintraege gleich benennen.
/// </summary>
public static class MasterDataLabels
{
    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["Vorname"] = "First name",
        ["Nachname"] = "Last name",
        ["Firma"] = "Company",
        ["Position"] = "Job title",
        ["E-Mail"] = "Email",
        ["Telefon"] = "Phone",
        ["Mobil"] = "Mobile phone",
        ["Straße"] = "Street address",
        ["PLZ"] = "Postal code",
        ["Ort"] = "City",
        ["Land"] = "Country",
        ["Nachricht / Anmerkung"] = "Message / comments",
        ["Newsletter abonnieren"] = "Subscribe to the newsletter",

        ["Branchen"] = "Industries",
        ["Architekt"] = "Architect",
        ["Bauelementehandel"] = "Building products supplier",
        ["Fensterbau"] = "Window manufacturing",
        ["Metallbau"] = "Metal construction",
        ["Sonstige"] = "Other",
        ["Interessen"] = "Interests",
        ["Neubau"] = "New construction",
        ["Sanierung"] = "Renovation",
        ["Lüftung"] = "Ventilation",
        ["Fenster"] = "Windows",
        ["Türen"] = "Doors",
        ["Materialien"] = "Materials",
        ["Bauelemente-Highlights"] = "Building products highlights",
        ["Rohbau-Highlights"] = "Structural construction highlights",
        ["Preisliste Bauelemente"] = "Building products price list",
        ["Preisliste Lüftung"] = "Ventilation price list",
        ["Folgeaktionen"] = "Follow-up",
        ["Rückruf"] = "Callback",
        ["Außendienst"] = "Sales representative",
        ["Muster"] = "Sample",
        ["Teams-Termin"] = "Microsoft Teams meeting"
    };

    /// <summary>Englische Fassung eines Standardeintrags, sonst der Text selbst.</summary>
    public static string Translate(string german) =>
        English.TryGetValue(german, out var translation) ? translation : german;
}
