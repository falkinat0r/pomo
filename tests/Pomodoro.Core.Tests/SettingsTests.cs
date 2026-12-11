using Pomodoro.Core.Models;

namespace Pomodoro.Core.Tests;

public class SettingsTests
{
    [Fact]
    public void Defaults_AreStandardPomodoro()
    {
        var s = AppSettings.CreateDefault();
        Assert.Equal(25, s.FocusMinutes);
        Assert.Equal(5, s.ShortBreakMinutes);
        Assert.Equal(15, s.LongBreakMinutes);
        Assert.Equal(4, s.FocusesBeforeLongBreak);
        Assert.False(s.AutoStartNextPhase);
        Assert.True(s.SoundEnabled);
        Assert.True(s.DesktopNotificationsEnabled);
        Assert.False(s.MinimizeToTray);
        Assert.Equal(CloseBehavior.MinimizeToTray, s.CloseBehavior);
        Assert.False(s.AlwaysOnTop);
        Assert.Equal(ThemeMode.System, s.Theme);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void FocusMinutes_ClampedToMinimum(int value)
    {
        var s = new AppSettings { FocusMinutes = value };
        s.Normalize();
        Assert.Equal(AppSettings.FocusMinutesMin, s.FocusMinutes);
    }

    [Theory]
    [InlineData(999)]
    [InlineData(100000)]
    public void FocusMinutes_ClampedToMaximum(int value)
    {
        var s = new AppSettings { FocusMinutes = value };
        s.Normalize();
        Assert.Equal(AppSettings.FocusMinutesMax, s.FocusMinutes);
    }

    [Fact]
    public void Normalize_IsIdempotent_AndClampsAll()
    {
        var s = new AppSettings
        {
            FocusMinutes = -1,
            ShortBreakMinutes = 0,
            LongBreakMinutes = 5000,
            FocusesBeforeLongBreak = 99,
        };
        s.Normalize().Normalize();
        Assert.Equal(AppSettings.FocusMinutesMin, s.FocusMinutes);
        Assert.Equal(AppSettings.ShortBreakMinutesMin, s.ShortBreakMinutes);
        Assert.Equal(AppSettings.LongBreakMinutesMax, s.LongBreakMinutes);
        Assert.Equal(AppSettings.FocusesBeforeLongBreakMax, s.FocusesBeforeLongBreak);
    }

    [Fact]
    public void DurationOf_ReturnsConfiguredDurations()
    {
        var s = new AppSettings { FocusMinutes = 30, ShortBreakMinutes = 7, LongBreakMinutes = 20 }.Normalize();
        Assert.Equal(TimeSpan.FromMinutes(30), s.DurationOf(PomodoroPhase.Focus));
        Assert.Equal(TimeSpan.FromMinutes(7), s.DurationOf(PomodoroPhase.ShortBreak));
        Assert.Equal(TimeSpan.FromMinutes(20), s.DurationOf(PomodoroPhase.LongBreak));
    }
}
