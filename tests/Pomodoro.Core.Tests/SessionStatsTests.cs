using Pomodoro.Core.Models;

namespace Pomodoro.Core.Tests;

public class SessionStatsTests
{
    [Fact]
    public void EnsureCurrentDay_SameDay_Unchanged()
    {
        var day = new DateOnly(2026, 12, 9);
        var stats = SessionStats.CreateForDay(day);
        stats.CompletedFocusPhases = 3;
        stats.FocusSecondsToday = 45 * 60;
        stats.FocusesInCycle = 2;

        var changed = stats.EnsureCurrentDay(day);

        Assert.False(changed);
        Assert.Equal(3, stats.CompletedFocusPhases);
        Assert.Equal(45 * 60, stats.FocusSecondsToday);
        Assert.Equal(2, stats.FocusesInCycle);
    }

    [Fact]
    public void EnsureCurrentDay_Rollover_ResetsDaily_KeepsCycle()
    {
        var yesterday = new DateOnly(2026, 12, 8);
        var today = new DateOnly(2026, 12, 9);
        var stats = SessionStats.CreateForDay(yesterday);
        stats.CompletedFocusPhases = 6;
        stats.FocusSecondsToday = 90 * 60;
        stats.FocusesInCycle = 3;

        var changed = stats.EnsureCurrentDay(today);

        Assert.True(changed);
        Assert.Equal(today, stats.Date);
        Assert.Equal(0, stats.CompletedFocusPhases);
        Assert.Equal(0, stats.FocusSecondsToday);
        Assert.Equal(3, stats.FocusesInCycle); // Zyklus überlebt den Tagwechsel
    }

    [Fact]
    public void EnsureCurrentDay_StaleFutureDate_ResetsDaily()
    {
        // Uhr wurde zurückgestellt: gespeicherter Tag liegt in der "Zukunft".
        var stats = SessionStats.CreateForDay(new DateOnly(2026, 12, 10));
        stats.CompletedFocusPhases = 2;
        stats.FocusesInCycle = 1;

        var changed = stats.EnsureCurrentDay(new DateOnly(2026, 12, 9));

        Assert.True(changed);
        Assert.Equal(0, stats.CompletedFocusPhases);
        Assert.Equal(1, stats.FocusesInCycle);
    }
}
