using ThemeMode = Pomodoro.Core.Models.ThemeMode;
using Pomodoro.Core.Models;

namespace Pomodoro.App;

/// <summary>Display-Optionen für ComboBoxen (deutsche Bezeichnungen).</summary>
public sealed record Option<T>(T Value, string Display);

public static class CloseBehaviorValues
{
    public static readonly IReadOnlyList<Option<CloseBehavior>> Values = new List<Option<CloseBehavior>>
    {
        new(CloseBehavior.MinimizeToTray, "In den System-Tray minimieren"),
        new(CloseBehavior.Exit, "Anwendung beenden"),
    };
}

public static class ThemeModeValues
{
    public static readonly IReadOnlyList<Option<ThemeMode>> Values = new List<Option<ThemeMode>>
    {
        new(ThemeMode.System, "System"),
        new(ThemeMode.Light, "Hell"),
        new(ThemeMode.Dark, "Dunkel"),
    };
}
