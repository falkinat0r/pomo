using Pomodoro.Core.Models;
using Pomodoro.Core.Persistence;

namespace Pomodoro.App.Services;

/// <summary>Lädt und speichert die Einstellungen unter %LOCALAPPDATA%\PomodoroTimer.</summary>
public sealed class SettingsService
{
    public AppSettings Load()
    {
        var settings = JsonStore.Load(AppPaths.SettingsFile, AppSettings.CreateDefault());
        settings.Normalize();
        return settings;
    }

    public void Save(AppSettings settings)
    {
        settings.Normalize();
        JsonStore.Save(AppPaths.SettingsFile, settings);
    }
}
