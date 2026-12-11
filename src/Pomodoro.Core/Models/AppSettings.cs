using Pomodoro.Core.Models;

namespace Pomodoro.Core.Models;

/// <summary>
/// Anwendereinstellungen. Alle Werte sind positiv beschränkt;
/// <see cref="Normalize"/> erzwingt die Grenzen (z. B. nach deserialisiertem JSON).
/// </summary>
public sealed class AppSettings
{
    public const int FocusMinutesMin = 1;
    public const int FocusMinutesMax = 180;
    public const int ShortBreakMinutesMin = 1;
    public const int ShortBreakMinutesMax = 60;
    public const int LongBreakMinutesMin = 1;
    public const int LongBreakMinutesMax = 120;
    public const int FocusesBeforeLongBreakMin = 1;
    public const int FocusesBeforeLongBreakMax = 12;

    public int FocusMinutes { get; set; } = 25;
    public int ShortBreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 15;
    public int FocusesBeforeLongBreak { get; set; } = 4;

    public bool AutoStartNextPhase { get; set; }
    public bool SoundEnabled { get; set; } = true;
    public bool DesktopNotificationsEnabled { get; set; } = true;

    /// <summary>App startet im System-Tray (Fenster bleibt beim Starten verborgen).</summary>
    public bool MinimizeToTray { get; set; }

    /// <summary>Verhalten der X-Taste des Hauptfensters.</summary>
    public CloseBehavior CloseBehavior { get; set; } = CloseBehavior.MinimizeToTray;
    public bool AlwaysOnTop { get; set; }
    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>Erzeugt eine Kopie mit Standardwerten (unverändert).</summary>
    public static AppSettings CreateDefault() => new();

    /// <summary>Klammert alle Felder in den erlaubten Bereich ein und gibt die (veränderte) Instanz zurück.</summary>
    public AppSettings Normalize()
    {
        FocusMinutes = Clamp(FocusMinutes, FocusMinutesMin, FocusMinutesMax);
        ShortBreakMinutes = Clamp(ShortBreakMinutes, ShortBreakMinutesMin, ShortBreakMinutesMax);
        LongBreakMinutes = Clamp(LongBreakMinutes, LongBreakMinutesMin, LongBreakMinutesMax);
        FocusesBeforeLongBreak = Clamp(FocusesBeforeLongBreak, FocusesBeforeLongBreakMin, FocusesBeforeLongBreakMax);

        if (CloseBehavior is not (CloseBehavior.MinimizeToTray or CloseBehavior.Exit))
            CloseBehavior = CloseBehavior.MinimizeToTray;
        if (Theme is not (ThemeMode.System or ThemeMode.Light or ThemeMode.Dark))
            Theme = ThemeMode.System;
        return this;
    }

    public TimeSpan FocusDuration => TimeSpan.FromMinutes(FocusMinutes);
    public TimeSpan ShortBreakDuration => TimeSpan.FromMinutes(ShortBreakMinutes);
    public TimeSpan LongBreakDuration => TimeSpan.FromMinutes(LongBreakMinutes);

    /// <summary>Gesamtdauer der Phase (aus den eingestellten Minutenwerten).</summary>
    public TimeSpan DurationOf(PomodoroPhase phase) => phase switch
    {
        PomodoroPhase.Focus => FocusDuration,
        PomodoroPhase.ShortBreak => ShortBreakDuration,
        PomodoroPhase.LongBreak => LongBreakDuration,
        _ => FocusDuration,
    };

    private static int Clamp(int value, int min, int max) =>
        value < min ? min : value > max ? max : value;
}
