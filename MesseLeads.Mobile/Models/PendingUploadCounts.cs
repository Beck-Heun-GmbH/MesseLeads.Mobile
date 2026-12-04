using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Was noch auf den Server wartet, nach Leads und Fotos getrennt.
/// </summary>
public sealed record PendingUploadCounts(int Leads, int Images)
{
    public static PendingUploadCounts Empty { get; } = new(0, 0);

    public int Total => Leads + Images;

    public bool HasAny => Total > 0;

    /// <summary>
    /// Ausformuliert fuer die Anzeige, zum Beispiel "3 Leads und 1 Foto".
    /// </summary>
    /// <remarks>
    /// Die Sprache kommt als Wert herein statt aus dem Lokalisierungsdienst:
    /// dieser Typ wird auch von den Tests uebersetzt, die ohne MAUI laufen.
    /// </remarks>
    public string Describe(AppLanguage language)
    {
        if (!HasAny)
        {
            return "";
        }

        var parts = new List<string>();

        if (Leads > 0)
        {
            parts.Add(Leads == 1
                ? AppTexts.Get(language, "Lead_CountOne")
                : AppTexts.Format(language, "Lead_CountFormat", Leads));
        }

        if (Images > 0)
        {
            parts.Add(Images == 1
                ? AppTexts.Get(language, "Lead_PhotoCountOne")
                : AppTexts.Format(language, "Lead_PhotoCountFormat", Images));
        }

        return string.Join(AppTexts.Get(language, "Lead_CountJoin"), parts);
    }
}
