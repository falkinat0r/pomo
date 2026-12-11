using Pomodoro.Core.Platform;
using System.Threading;

namespace Pomodoro.Core.Tests;

/// <summary>
/// Single-Instance-Szenarien – nur auf Windows relevant (benannte Kernel-Objekte).
/// Verwendet pro Testlauf eindeutige Objekte-Namen, damit die Tests nicht mit
/// einer tatsächlich laufenden App-Instanz kollidieren.
/// </summary>
[Collection("SingleInstance")]
public class SingleInstanceGuardTests
{
    private static string NewName(string prefix) =>
        $@"Local\PomodoroTimer.Test.{prefix}.{Guid.NewGuid():N}";

    [Fact]
    public void SecondStart_Fails_AndSignals_FirstInstance()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var first = AcquireOrThrow();
        var signaled = new ManualResetEventSlim(false);
        first.ShowRequested += (_, _) => signaled.Set();

        SingleInstanceGuard? second;
        Assert.False(SingleInstanceGuard.TryAcquire(MutexName, ShowName, out second),
            "Zweiter Start muss scheitern");
        Assert.Null(second);

        // Der gescheiterte zweite Start hat das Show-Signal der laufenden Instanz gesetzt.
        Assert.True(signaled.Wait(TimeSpan.FromSeconds(5)), "ShowSignal ist nicht eingetroffen");
    }

    [Fact]
    public void AfterDispose_ThirdStart_Succeeds()
    {
        if (!OperatingSystem.IsWindows()) return;

        var first = AcquireOrThrow();
        first.Dispose();

        var reacquired = AcquireOrThrow();
        Assert.NotNull(reacquired);
        reacquired.Dispose();
    }

    // Pro Instanz eindeutig, aber innerhalb eines Tests stabil (2. Start muss dieselben Namen sehen).
    private static string MutexName = NewName("Mutex");
    private static string ShowName = NewName("Show");

    private static SingleInstanceGuard AcquireOrThrow()
    {
        bool acquired;
        SingleInstanceGuard? guard;
        Assert.True((acquired = SingleInstanceGuard.TryAcquire(MutexName, ShowName, out guard)));
        Assert.NotNull(guard);
        return guard!;
    }
}
