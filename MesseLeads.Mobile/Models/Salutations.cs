namespace MesseLeads.Mobile.Models;

/// <summary>
/// Erlaubte Anreden fuer die Auswahl im Wizard. Spiegelt die feste Liste des
/// Servers (<c>CrmGenders</c>); der Server nutzt die Anrede als Matchup-Feld
/// und normalisiert den Wert, Unbekanntes verwirft er. Bei Bedarf liefert der
/// Server die Liste auch ueber <c>GET /api/mobile/config/salutations</c>.
/// </summary>
public static class Salutations
{
    public const string Male = "Herr";
    public const string Female = "Frau";
    public const string Diverse = "Divers";

    public static readonly IReadOnlyList<string> All = [Male, Female, Diverse];
}
