using MesseLeads.Mobile.Models;

namespace MesseLeads.Mobile.Services;

public sealed class QwenBusinessCardPromptBuilder
{
    public string Build(string ocrText, BusinessCardSide side = BusinessCardSide.Front)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ocrText);

        return side == BusinessCardSide.Back
            ? BuildBack(ocrText)
            : BuildFront(ocrText);
    }

    private static string BuildFront(string ocrText)
    {
        return $$"""
<|im_start|>system
Du extrahierst Kontaktdaten aus OCR-Texten von Visitenkarten.
Antworte ausschliesslich mit genau einem gueltigen JSON-Objekt.
Erfinde keine Werte. Nicht vorhandene oder unsichere Werte muessen null sein.
Trenne Vorname und Nachname.
Entferne Titel wie Dr., Prof. oder Dipl.-Ing. aus firstName/lastName.
Waehle als Person bevorzugt eine eigene Namenszeile, besonders mit Titel wie Dr. oder Prof.
Namen in Firmenzeilen wie "Firma - Inhabername" gehoeren zur company, nicht automatisch zur Kontaktperson.
Company darf ueber mehrere Zeilen gehen. Kombiniere Firmenname, Inhaber-/Namenszusatz und Rechtsform.
Ordne Tel., Telefon und Phone zu phone.
Ordne nur Mobil, Mobile, Cell oder Handy zu mobile.
Faxnummern duerfen nie in phone oder mobile uebernommen werden.
Eine Regionsbezeichnung ist keine Adresse.
Verwende exakt diese JSON-Felder:
{
  "firstName": null,
  "lastName": null,
  "company": null,
  "jobTitle": null,
  "email": null,
  "phone": null,
  "mobile": null,
  "website": null,
  "street": null,
  "zipCode": null,
  "city": null,
  "country": null
}
<|im_end|>
<|im_start|>user
OCR-TEXT:
{{ocrText.Trim()}}
<|im_end|>
<|im_start|>assistant
""";
    }

    /// <summary>
    /// Fassung fuer die Rueckseite.
    /// </summary>
    /// <remarks>
    /// Die Rueckseite traegt meist nur Anschrift und Webadresse, daneben aber
    /// Werbezeilen, Produktnamen, Oeffnungszeiten oder dieselben Angaben in
    /// einer zweiten Sprache. Mit dem Prompt der Vorderseite, der eine Person
    /// erwartet, macht das Modell daraus prompt einen Vor- und Nachnamen.
    ///
    /// Deshalb hier ausdruecklich: Leere Felder sind der Normalfall, und was
    /// keine Kontaktangabe ist, bleibt draussen. Die Felder sind dieselben -
    /// was die Rueckseite nicht hergibt, bleibt null und wird spaeter ohnehin
    /// nur in leere Felder uebernommen.
    /// </remarks>
    private static string BuildBack(string ocrText)
    {
        return $$"""
<|im_start|>system
Du extrahierst Kontaktdaten aus dem OCR-Text der RUECKSEITE einer Visitenkarte.
Antworte ausschliesslich mit genau einem gueltigen JSON-Objekt.
Erfinde keine Werte. Nicht vorhandene oder unsichere Werte muessen null sein.
Die meisten Felder sind hier leer - das ist richtig so und kein Fehler.
Die Rueckseite traegt haeufig nur Anschrift und Webadresse.
Werbezeilen, Slogans, Produktnamen, Oeffnungszeiten, Bankverbindungen,
Registernummern und Wegbeschreibungen sind keine Kontaktangaben und bleiben null.
Mache aus einem Slogan oder einem Produktnamen niemals eine Person oder eine Firma.
Steht kein Personenname da, bleiben firstName und lastName null.
Entferne Titel wie Dr., Prof. oder Dipl.-Ing. aus firstName/lastName.
Company darf ueber mehrere Zeilen gehen. Kombiniere Firmenname und Rechtsform.
Ordne Tel., Telefon und Phone zu phone.
Ordne nur Mobil, Mobile, Cell oder Handy zu mobile.
Faxnummern duerfen nie in phone oder mobile uebernommen werden.
Eine Regionsbezeichnung ist keine Adresse.
Steht dieselbe Angabe in zwei Sprachen, nimm sie nur einmal.
Verwende exakt diese JSON-Felder:
{
  "firstName": null,
  "lastName": null,
  "company": null,
  "jobTitle": null,
  "email": null,
  "phone": null,
  "mobile": null,
  "website": null,
  "street": null,
  "zipCode": null,
  "city": null,
  "country": null
}
<|im_end|>
<|im_start|>user
OCR-TEXT:
{{ocrText.Trim()}}
<|im_end|>
<|im_start|>assistant
""";
    }
}
