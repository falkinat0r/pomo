namespace Pomodoro.Core.Time;

/// <summary>
/// Abstrahierte Zeitquelle. Die Timer-Logik ist vollständig gegen eine
/// injizierte <see cref="ITimeSource"/> testbar, ohne echte Uhr oder UI zu benötigen.
/// </summary>
public interface ITimeSource
{
    /// <summary>Monotone Ticks (QueryPerformanceCounter-basiert, nie rückwärts, friert im Sleep).</summary>
    long MonotonicTicks { get; }

    /// <summary>Ticks pro Sekunde der monotonen Uhr.</summary>
    long MonotonicFrequency { get; }

    /// <summary>Absolute Wall-Clock-Zeit (UTC).</summary>
    DateTime UtcNow { get; }
}

/// <summary>Produktions-Implementation auf Basis von <see cref="System.Diagnostics.Stopwatch"/> und <see cref="DateTime.UtcNow"/>.</summary>
public sealed class SystemTimeSource : ITimeSource
{
    public long MonotonicTicks => System.Diagnostics.Stopwatch.GetTimestamp();
    public long MonotonicFrequency => System.Diagnostics.Stopwatch.Frequency;
    public DateTime UtcNow => DateTime.UtcNow;
}
