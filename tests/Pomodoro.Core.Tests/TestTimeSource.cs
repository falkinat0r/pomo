using Pomodoro.Core.Time;

namespace Pomodoro.Core.Tests;

/// <summary>
/// Deterministische Fake-Uhr. Monotone Ticks: 10 000 Ticks/Sekunde (1 Tick = 100 µs).
/// </summary>
public sealed class TestTimeSource : ITimeSource
{
    public const long TicksPerSecond = 10_000;

    private long _monoTicks;
    private DateTime _utcNow;

    public TestTimeSource(DateTime? utcNow = null)
    {
        _utcNow = utcNow ?? new DateTime(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);
    }

    public long MonotonicTicks => _monoTicks;
    public long MonotonicFrequency => TicksPerSecond;
    public DateTime UtcNow => _utcNow;

    /// <summary>Realzeit voranschalten (monoton und Wall-Clock).</summary>
    public void Advance(TimeSpan by)
    {
        _monoTicks += (long)(by.TotalSeconds * TicksPerSecond);
        _utcNow = _utcNow.Add(by);
    }

    /// <summary>Nur Wall-Clock verschieben (Systemzeit ändern).</summary>
    public void ShiftWallClock(TimeSpan by) => _utcNow = _utcNow.Add(by);

    /// <summary>
    /// Simuliert Windows-Sleep: die monote Uhr friert ein, die Wall-Clock läuft weiter.
    /// </summary>
    public void SimulateSleep(TimeSpan duration) => _utcNow = _utcNow.Add(duration);
}
