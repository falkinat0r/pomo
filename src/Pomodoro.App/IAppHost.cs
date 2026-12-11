namespace Pomodoro.App;

/// <summary>
/// Schnittstelle zwischen ViewModel und App-Schicht (Fenster/Tray).
/// Vermeidet Zirkularität und hält die ViewModel testbar.
/// </summary>
public interface IAppHost
{
    /// <summary>Handle des Hauptfensters (für Taskbar-Flash-Fallback).</summary>
    IntPtr MainWindowHandle { get; }

    /// <summary>True, wenn mindestens ein Fenster (Haupt/Mini) sichtbar ist.</summary>
    bool AnyWindowVisible { get; }

    /// <summary>Tray-Icon/-Tooltip/-Menüaktualisierung (vom UI-Thread aufrufen).</summary>
    void UpdateTray();

    void OpenSettings();
    void ToggleMiniMode();
    void CloseMiniShowMain();
}
