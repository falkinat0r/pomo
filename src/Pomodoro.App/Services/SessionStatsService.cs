using Pomodoro.Core.Models;
using Pomodoro.Core.Persistence;

namespace Pomodoro.App.Services;

/// <summary>
/// Lokale Sitzungsstatistik (heute). Kein Cloud, keine Telemetrie.
/// Aufrufe erfolgen ausschließlich vom UI-Thread – kein Locking nötig.
/// </summary>
public sealed class SessionStatsService
{
    private readonly SessionStats _stats;

    public SessionStats Stats => _stats;

    public SessionStatsService()
    {
        // "Heute" = lokales Datum (Tagwechsel um lokale Mitternacht)
        var today = DateOnly.FromDateTime(DateTime.Now);
        _stats = JsonStore.Load(AppPaths.StatsFile, SessionStats.CreateForDay(today));
        if (_stats.EnsureCurrentDay(today))
            Save();
    }

    /// <summary>Vermerkt eine natürlich abgeschlossene Fokusphase.</summary>
    public void RecordFocusCompletion(TimeSpan elapsed)
    {
        _stats.CompletedFocusPhases++;
        _stats.FocusSecondsToday += Math.Max(0, (int)Math.Round(elapsed.TotalSeconds));
        Save();
    }

    /// <summary>Spiegelt den Zyklusfortschritt der Engine für die Persistenz.</summary>
    public void SetCycleProgress(int focusesInCycle)
    {
        if (_stats.FocusesInCycle == focusesInCycle)
            return;
        _stats.FocusesInCycle = Math.Max(0, focusesInCycle);
        Save();
    }

    public string TodayDisplay
    {
        get
        {
            if (_stats.CompletedFocusPhases == 0 && _stats.FocusSecondsToday == 0)
                return "Heute noch keine Fokusphasen";

            var phases = _stats.CompletedFocusPhases == 1
                ? "1 Fokusphase"
                : $"{_stats.CompletedFocusPhases} Fokusphasen";
            var minutes = (int)Math.Round(_stats.FocusSecondsToday / 60.0);
            return $"{phases} · {minutes} Min Fokus";
        }
    }

    public void Save() => JsonStore.Save(AppPaths.StatsFile, _stats);
}
