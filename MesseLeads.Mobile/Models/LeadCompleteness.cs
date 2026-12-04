using System.Text.Json;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Beurteilt, ob ein Lead nach der Messe noch brauchbar ist.
/// </summary>
/// <remarks>
/// Weder der Wizard noch der Server kennen Pflichtfelder - ein Lead geht auch
/// voellig leer durch. Diese Regel ist deshalb eine Festlegung der App, keine
/// uebernommene Vorgabe, und steht absichtlich an einer einzigen Stelle: Soll
/// kuenftig etwas anderes zaehlen, wird genau hier geschraubt.
///
/// Gewaehlt ist, was man am Montag nach der Messe braucht, um den Kontakt
/// anzugehen: ein Name, ein Rueckkanal, und wofuer er sich interessiert hat.
/// Alles andere - Anschrift, Besuchstag, Notizen - ist hilfreich, aber kein
/// Grund, einen Lead als unvollstaendig zu markieren.
/// </remarks>
public static class LeadCompleteness
{
    public static LeadCompletenessResult Evaluate(LocalLead lead)
    {
        var missing = new List<string>();

        if (string.IsNullOrWhiteSpace(lead.Company) &&
            string.IsNullOrWhiteSpace(lead.LastName))
        {
            missing.Add("Lead_MissingCompanyOrName");
        }

        if (string.IsNullOrWhiteSpace(lead.Email) &&
            string.IsNullOrWhiteSpace(lead.Phone) &&
            string.IsNullOrWhiteSpace(lead.Mobile))
        {
            missing.Add("Lead_MissingEmailOrPhone");
        }

        if (!HasAnySelection(lead.SelectionsJson))
        {
            missing.Add("Lead_MissingSelection");
        }

        return new LeadCompletenessResult(missing);
    }

    private static bool HasAnySelection(string? selectionsJson)
    {
        if (string.IsNullOrWhiteSpace(selectionsJson))
        {
            return false;
        }

        try
        {
            var selections = JsonSerializer.Deserialize<List<LocalSelection>>(selectionsJson);

            return selections is { Count: > 0 };
        }
        catch
        {
            // Unlesbares JSON wie "keine Auswahl" behandeln. Den Lead deshalb
            // als unvollstaendig zu zeigen ist die harmlosere Richtung.
            return false;
        }
    }
}

public sealed class LeadCompletenessResult
{
    public LeadCompletenessResult(IReadOnlyList<string> missing)
    {
        Missing = missing;
    }

    /// <summary>Textschluessel der fehlenden Angaben, nicht die Beschriftungen.</summary>
    public IReadOnlyList<string> Missing { get; }

    public bool IsComplete => Missing.Count == 0;

    /// <summary>
    /// Beschreibung in der angegebenen Sprache. Die Sprache kommt als Wert
    /// herein, weil dieser Typ auch in den Tests ohne MAUI laeuft.
    /// </summary>
    public string Text(AppLanguage language) => IsComplete
        ? AppTexts.Get(language, "Lead_Complete")
        : AppTexts.Format(language, "Lead_MissingFormat",
            string.Join(" · ", Missing.Select(x => AppTexts.Get(language, x))));
}
