namespace MesseLeads.Mobile.Models;

/// <summary>
/// Schutz der Offline-Anmeldung gegen Raten und zurueckgestellte Uhren.
/// </summary>
/// <remarks>
/// Ohne Verbindung prueft die App das Passwort allein gegen den lokalen
/// Abdruck. Zwei Luecken hatte das:
/// <list type="bullet">
/// <item>Beliebig viele Versuche. Der Abdruck bremst jeden einzelnen, aber
/// nichts hielt jemanden davon ab, an einem herumliegenden Geraet
/// durchzuprobieren. Nach <see cref="FreeAttempts"/> Fehlversuchen sperrt die
/// Offline-Anmeldung jetzt, und die Sperre verdoppelt sich mit jedem weiteren
/// Fehlversuch bis <see cref="MaximumLockout"/>.</item>
/// <item>Die Offline-Frist hing an der Geraeteuhr. Wer sie zurueckstellte,
/// verlaengerte die Frist nach Belieben. Der Waechter merkt sich den spaetesten
/// Zeitpunkt, den er gesehen hat, und rechnet nie mit einer frueheren Zeit.
/// Das schuetzt, sobald die App nach dem letzten Online-Kontakt ueberhaupt
/// einmal lief; eine Uhr, die vor jeder Nutzung zurueckgestellt wurde, kann
/// ohne vertrauenswuerdige Zeitquelle niemand erkennen.</item>
/// </list>
/// Reine Logik ohne Speicherzugriff, damit sie sich testen laesst.
/// </remarks>
public sealed class OfflineLoginGuard
{
    /// <summary>So viele Fehlversuche bleiben folgenlos.</summary>
    public const int FreeAttempts = 5;

    /// <summary>Erste Sperre nach dem letzten freien Versuch.</summary>
    public static readonly TimeSpan FirstLockout = TimeSpan.FromMinutes(1);

    /// <summary>Laenger wird nie gesperrt.</summary>
    public static readonly TimeSpan MaximumLockout = TimeSpan.FromMinutes(60);

    public int FailedAttempts { get; set; }

    public DateTime? LockedUntilUtc { get; set; }

    /// <summary>Der spaeteste Zeitpunkt, den die App bisher gesehen hat.</summary>
    public DateTime LastSeenUtc { get; set; }

    /// <summary>
    /// Die Zeit, mit der gerechnet wird: nie frueher als schon einmal gesehen.
    /// </summary>
    public DateTime EffectiveNow(DateTime utcNow) =>
        utcNow > LastSeenUtc ? utcNow : LastSeenUtc;

    /// <summary>Merkt sich die aktuelle Zeit, falls sie die spaeteste ist.</summary>
    public void Observe(DateTime utcNow)
    {
        if (utcNow > LastSeenUtc)
        {
            LastSeenUtc = utcNow;
        }
    }

    public bool IsLockedAt(DateTime utcNow) =>
        LockedUntilUtc is { } until && EffectiveNow(utcNow) < until;

    /// <summary>Wie lange die Sperre noch dauert, oder null.</summary>
    public TimeSpan? RemainingLockout(DateTime utcNow) =>
        IsLockedAt(utcNow) ? LockedUntilUtc!.Value - EffectiveNow(utcNow) : null;

    public void RegisterFailure(DateTime utcNow)
    {
        Observe(utcNow);
        FailedAttempts++;

        if (FailedAttempts < FreeAttempts)
        {
            return;
        }

        LockedUntilUtc = EffectiveNow(utcNow) + LockoutFor(FailedAttempts);
    }

    public void RegisterSuccess(DateTime utcNow)
    {
        Observe(utcNow);
        FailedAttempts = 0;
        LockedUntilUtc = null;
    }

    /// <summary>
    /// Nach einer Anmeldung am Server: Der Server hat Benutzer und Passwort
    /// bestaetigt, alles beginnt von vorn - auch die Uhr. War sie zuvor
    /// versehentlich in die Zukunft gestellt, sperrte sonst der gemerkte
    /// Zeitpunkt die Offline-Anmeldung auf Dauer.
    /// </summary>
    public void ResetAfterOnlineLogin(DateTime utcNow)
    {
        FailedAttempts = 0;
        LockedUntilUtc = null;
        LastSeenUtc = utcNow;
    }

    public static TimeSpan LockoutFor(int failedAttempts)
    {
        if (failedAttempts < FreeAttempts)
        {
            return TimeSpan.Zero;
        }

        var doublings = Math.Min(failedAttempts - FreeAttempts, 10);
        var lockout = TimeSpan.FromTicks(FirstLockout.Ticks << doublings);

        return lockout > MaximumLockout ? MaximumLockout : lockout;
    }
}
