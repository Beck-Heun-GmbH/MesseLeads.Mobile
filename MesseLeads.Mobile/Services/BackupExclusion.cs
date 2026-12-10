using System.Diagnostics;
#if IOS || MACCATALYST
using Foundation;
#endif

namespace MesseLeads.Mobile.Services;

/// <summary>
/// Haelt Lead-Daten aus der Geraetesicherung heraus.
/// </summary>
/// <remarks>
/// Unter Android schliessen die Backup-Regeln im Manifest die Daten bereits
/// aus. Unter iOS landeten Lead-Datenbank und Kartenfotos bisher in der
/// iCloud- bzw. Rechnersicherung des Geraets - personenbezogene Daten von
/// Messebesuchern in einem privaten Backup, ausserhalb jeder Kontrolle der
/// Firma. Das Kennzeichen gilt fuer eine Datei oder fuer ein Verzeichnis samt
/// Inhalt.
///
/// Die Kehrseite: Nach dem Wiederherstellen eines Geraets aus einer Sicherung
/// sind nicht hochgeladene Leads weg. Das ist dieselbe Abwaegung wie unter
/// Android.
/// </remarks>
public static class BackupExclusion
{
    public static void Exclude(string path)
    {
#if IOS || MACCATALYST
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                return;
            }

            using var url = NSUrl.FromFilename(path);

            if (!url.SetResource(NSUrl.IsExcludedFromBackupKey, NSNumber.FromBoolean(true), out var error))
            {
                Debug.WriteLine($"Sicherungsausschluss fehlgeschlagen ({path}): {error?.LocalizedDescription}");
            }
        }
        catch (Exception ex)
        {
            // Die App muss auch ohne das Kennzeichen funktionieren.
            Debug.WriteLine($"Sicherungsausschluss fehlgeschlagen ({path}): {ex}");
        }
#else
        _ = path;
#endif
    }
}
