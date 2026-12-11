using SQLite;

namespace MesseLeads.Mobile.Models;

public sealed class LocalLead
{
    [PrimaryKey]
    public Guid LocalId { get; set; } = Guid.NewGuid();

    public int? ServerId { get; set; }

    public string SyncStatus { get; set; } = "Draft";

    public int SyncRetryCount { get; set; }

    public string? LastSyncError { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LastSyncedUtc { get; set; }

    /// <summary>
    /// Fruehester Zeitpunkt fuer den naechsten automatischen Versuch.
    /// </summary>
    /// <remarks>
    /// Haelt einen Lead zurueck, der gerade erst gescheitert ist - sonst
    /// rennt jeder automatische Lauf erneut in denselben Serverfehler und
    /// treibt <see cref="SyncRetryCount"/> hoch, ohne dass sich etwas
    /// aendert. Gilt nur fuer automatische Laeufe: Wer selbst auf
    /// "Synchronisieren" oder "Erneut versuchen" tippt, meint jetzt.
    /// </remarks>
    public DateTime? NextRetryUtc { get; set; }

    /// <summary>
    /// Anrede der Person (Herr / Frau / Divers). Optionales CRM-Matchup-Feld.
    /// Der Server normalisiert den Wert und verwirft Unbekanntes.
    /// </summary>
    public string? Gender { get; set; }

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string? Company { get; set; }

    public string? JobTitle { get; set; }

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Mobile { get; set; }

    public string? Street { get; set; }

    public string? ZipCode { get; set; }

    public string? City { get; set; }

    public string? Country { get; set; }

    public string? Website { get; set; }

    public string? TradeFairKey { get; set; }

    public string? TradeFair { get; set; }

    public string? VisitDay { get; set; }

    /// <summary>
    /// Der wievielte Tag der Messe das Erfassungsdatum war - 1 = erster
    /// Messetag. Wird beim Anlegen aus dem Zeitraum der gewaehlten Messe
    /// bestimmt; null, wenn kein Zeitraum gepflegt ist oder der Lead
    /// ausserhalb der Messe entstand.
    /// </summary>
    public int? VisitDayNumber { get; set; }

    public string? OwnerUser { get; set; }

    /// <summary>
    /// Besitzer des Leads, siehe <c>AuthSessionService.GetOwnerKeyAsync</c>.
    /// Anders als <see cref="OwnerUser"/> dient dieses Feld nicht der Anzeige,
    /// sondern der Abgrenzung auf geteilten Geraeten.
    /// </summary>
    [Indexed]
    public string? OwnerKey { get; set; }

    public bool WantsNewsletter { get; set; }

    public string? FollowUpNotes { get; set; }
    public DateTime? FollowUpDate { get; set; }
    public TimeSpan? FollowUpTime { get; set; }

    // Null steht für die Standarddauer, auch bei Entwürfen aus älteren App-Versionen.
    public int? FollowUpDurationMinutes { get; set; }

    public const int DefaultFollowUpDurationMinutes = 30;

    [Ignore]
    public DateTime? FollowUpAppointment => CreateFollowUpAppointment(FollowUpDate, FollowUpTime);

    [Ignore]
    public DateTime? FollowUpAppointmentEnd => CalculateFollowUpAppointmentEnd(
        FollowUpAppointment, FollowUpDurationMinutes ?? DefaultFollowUpDurationMinutes);

    internal static DateTime? CreateFollowUpAppointment(DateTime? date, TimeSpan? time) =>
        date is { } selectedDate && time is { } selectedTime
            ? DateTime.SpecifyKind(selectedDate.Date + selectedTime, DateTimeKind.Unspecified)
            : null;

    internal static DateTime? CalculateFollowUpAppointmentEnd(DateTime? start, int durationMinutes)
    {
        // Der CRM-Export führt das Terminende als Uhrzeit am Startdatum.
        if (start is not { } appointment || durationMinutes <= 0 ||
            appointment.TimeOfDay + TimeSpan.FromMinutes(durationMinutes) >= TimeSpan.FromDays(1))
        {
            return null;
        }

        return appointment.AddMinutes(durationMinutes);
    }

    public string SelectionsJson { get; set; } = "[]";

    /// <summary>
    /// Woher die Kontaktfelder stammen, als JSON (siehe ContactFieldSources).
    /// Nur fuer die Anzeige auf dem Geraet; geht nicht zum Server.
    /// </summary>
    public string? FieldSourcesJson { get; set; }
}
