using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Pomodoro.App;

/// <summary>
/// Mappt <see cref="DotState"/> auf Brush/StrokeThickness für die Zyklus-Punkte.
/// ConverterParameter: "Fill" | "Stroke" | "Thickness".
/// </summary>
public sealed class DotStateConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DotState state)
            return Brushes.Transparent;

        var resources = Application.Current?.Resources;
        return parameter?.ToString() switch
        {
            "Fill" => state switch
            {
                DotState.Completed => resources?["AccentBrush"] ?? Brushes.Transparent,
                DotState.Current => Brushes.Transparent,
                _ => resources?["RingTrackBrush"] ?? Brushes.Transparent,
            },
            "Stroke" => state == DotState.Current
                ? resources?["AccentBrush"] ?? Brushes.Transparent
                : Brushes.Transparent,
            "Thickness" => state == DotState.Current ? 2.0 : 0.0,
            _ => Brushes.Transparent,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>leere/null-String → Collapsed, sonst Visible.</summary>
public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
