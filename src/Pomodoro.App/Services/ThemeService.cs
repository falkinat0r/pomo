using System.Windows;
using Microsoft.Win32;
using ThemeMode = Pomodoro.Core.Models.ThemeMode;

namespace Pomodoro.App.Services;

/// <summary>
/// Hell-/Dunkel-Theme-Wechsel. Das Theme-ResourceDictionary ist Eintrag [0]
/// in Application.Resources.MergedDictionaries; Styles verweisen per
/// DynamicResource → Swap ohne Neuladen der Styles.
/// </summary>
public sealed class ThemeService
{
    private static readonly Uri LightUri = new("Resources/Theme.Light.xaml", UriKind.Relative);
    private static readonly Uri DarkUri = new("Resources/Theme.Dark.xaml", UriKind.Relative);

    private bool _applied;

    public ThemeMode Mode { get; private set; } = ThemeMode.System;

    public void Apply(ThemeMode mode)
    {
        Mode = mode;
        bool isDark = mode switch
        {
            ThemeMode.Dark => true,
            ThemeMode.Light => false,
            _ => IsSystemDark(),
        };

        var dict = new ResourceDictionary { Source = isDark ? DarkUri : LightUri };
        var merged = Application.Current.Resources.MergedDictionaries;
        if (_applied)
            merged[0] = dict;
        else
        {
            // Theme wird immer an Position [0] vor den Styles platziert
            merged.Insert(0, dict);
            _applied = true;
        }
    }

    /// <summary>System-Theme-Einstellung neu lesen (z. B. nach Windows-Theme-Wechsel).</summary>
    public void RefreshSystem()
    {
        if (Mode == ThemeMode.System)
            Apply(ThemeMode.System);
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }
}
