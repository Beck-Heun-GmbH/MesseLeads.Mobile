namespace MesseLeads.Mobile.Models;

/// <summary>
/// Welche Seite einer Visitenkarte ausgewertet wird.
/// </summary>
/// <remarks>
/// Die beiden Seiten tragen verschiedene Dinge: vorne steht die Person, hinten
/// oft nur Anschrift und Webadresse, dazu Werbezeilen, Produktlisten oder eine
/// zweite Sprachfassung. Das Sprachmodell braucht diesen Unterschied, sonst
/// macht es aus einem Werbespruch eine Person.
/// </remarks>
public enum BusinessCardSide
{
    Front,
    Back
}
