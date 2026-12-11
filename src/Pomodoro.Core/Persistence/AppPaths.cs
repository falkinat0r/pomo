namespace Pomodoro.Core.Persistence;

/// <summary>Zentrale Speicherorte. Alles im Benutzerprofil, kein Programmverzeichnis, kein Admin.</summary>
public static class AppPaths
{
    public const string AppFolderName = "PomodoroTimer";

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName);

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public static string StatsFile => Path.Combine(DataDirectory, "stats.json");

    /// <summary>Verzeichnis für kurzlebige Hilfsdateien (z. B. generierte Klang-Files).</summary>
    public static string TempDirectory =>
        Path.Combine(Path.GetTempPath(), AppFolderName);
}
