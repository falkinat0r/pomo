namespace Pomodoro.Core.Models;

/// <summary>Phasen des Pomodoro-Zyklus.</summary>
public enum PomodoroPhase
{
    Focus,
    ShortBreak,
    LongBreak,
}

/// <summary>Zustand des Timers.</summary>
public enum TimerState
{
    /// <summary>Kein Timer läuft; die angezeigte Zeit ist die volle Phasendauer.</summary>
    Idle,
    Running,
    Paused,
}

/// <summary>Verhalten beim Schließen des Hauptfensters.</summary>
public enum CloseBehavior
{
    /// <summary>Fenster in den System-Tray minimieren, Timer läuft weiter.</summary>
    MinimizeToTray,

    /// <summary>Anwendung vollständig beenden.</summary>
    Exit,
}

/// <summary>Farbthema.</summary>
public enum ThemeMode
{
    /// <summary>Windows-Einstellung (Hell/Dunkel) folgen.</summary>
    System,
    Light,
    Dark,
}
