namespace Pomodoro.Core.Models;

/// <summary>
/// Lokale Sitzungsstatistik (heute). Wird in <c>%LOCALAPPDATA%\PomodoroTimer\stats.json</c> persistiert.
/// Keine Cloud-Anbindung, keine Telemetrie.
/// </summary>
public sealed class SessionStats
{
    /// <summary>Kalenderdatum (UTC) des gespeicherten Tages.</summary>
    public DateOnly Date { get; set; } = DateOnly.MinValue;

    /// <summary>Heute natürlich abgeschlossene Fokusphasen.</summary>
    public int CompletedFocusPhases { get; set; }

    /// <summary>Gesamte heutige Fokuszeit (nur natürlich abgeschlossene Phasen).</summary>
    public int FocusSecondsToday { get; set; }

    /// <summary>Fokusphasen im aktuellen Zyklus (über Neustart hinweg persistent).</summary>
    public int FocusesInCycle { get; set; }

    public static SessionStats CreateForDay(DateOnly date) => new()
    {
        Date = date,
        CompletedFocusPhases = 0,
        FocusSecondsToday = 0,
        FocusesInCycle = 0,
    };

    /// <summary>
    /// Stellt sicher, dass die Statistik auf <paramref name="today"/> zeigt.
    /// Bei Tag-Rollover werden Tageswerte zurückgesetzt; der Zyklusfortschritt bleibt erhalten.
    /// Gibt an, ob die Statistik geändert wurde.
    /// </summary>
    public bool EnsureCurrentDay(DateOnly today)
    {
        if (Date == today)
            return false;

        if (Date < today)
        {
            // Tagwechsel: Tageswerte zurücksetzen, Zyklusfortschritt behalten.
            Date = today;
            CompletedFocusPhases = 0;
            FocusSecondsToday = 0;
            return true;
        }

        // Uhr wurde zurückgestellt oder Daten stammen aus der Zukunft:
        // sicherheitshalber den Tag neu beginnen, Zyklusfortschritt behalten.
        Date = today;
        CompletedFocusPhases = 0;
        FocusSecondsToday = 0;
        return true;
    }
}
