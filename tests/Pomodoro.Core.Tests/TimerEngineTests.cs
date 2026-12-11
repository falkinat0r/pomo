using Pomodoro.Core.Models;
using Pomodoro.Core.Tests;

namespace Pomodoro.Core.Tests;

public class TimerEngineTests
{
    private static readonly TimeSpan Focus = TimeSpan.FromMinutes(25);
    private static readonly TimeSpan ShortBreak = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LongBreak = TimeSpan.FromMinutes(15);

    private static (TimerEngine Engine, TestTimeSource Clock, AppSettings Settings) Create(
        bool autoStart = false,
        int focus = 25, int shortBreak = 5, int longBreak = 15, int beforeLong = 4)
    {
        var settings = new AppSettings
        {
            FocusMinutes = focus,
            ShortBreakMinutes = shortBreak,
            LongBreakMinutes = longBreak,
            FocusesBeforeLongBreak = beforeLong,
            AutoStartNextPhase = autoStart,
        };
        var clock = new TestTimeSource();
        return (new TimerEngine(settings, clock), clock, settings);
    }

    private sealed class Collector
    {
        public List<PhaseCompletedEventArgs> Completed { get; } = new();
        public void Attach(TimerEngine engine) => engine.PhaseCompleted += (_, e) => Completed.Add(e);
    }

    [Fact]
    public void InitialSnapshot_IsIdle_Focus_FullDuration()
    {
        var (engine, _, _) = Create();
        var snap = engine.Snapshot;
        Assert.Equal(TimerState.Idle, snap.State);
        Assert.Equal(PomodoroPhase.Focus, snap.Phase);
        Assert.Equal(Focus, snap.Remaining);
        Assert.Equal(Focus, snap.PhaseDuration);
        Assert.Equal(0, snap.FocusesInCycle);
    }

    [Fact]
    public void Start_Runs_And_CountsDownOnMonotonicClock()
    {
        var (engine, clock, _) = Create();
        engine.Start();

        clock.Advance(TimeSpan.FromSeconds(10));
        var snap = engine.Snapshot;
        Assert.Equal(TimerState.Running, snap.State);
        Assert.Equal(Focus - TimeSpan.FromSeconds(10), snap.Remaining);
    }

    [Fact]
    public void Pause_Fixes_Remaining_And_Resume_Continues()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        clock.Advance(TimeSpan.FromSeconds(10));
        engine.Pause();

        clock.Advance(TimeSpan.FromHours(2)); // Pause-Zeit zählt nicht
        Assert.Equal(Focus - TimeSpan.FromSeconds(10), engine.Snapshot.Remaining);

        engine.Resume();
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(Focus - TimeSpan.FromSeconds(20), engine.Snapshot.Remaining);
    }

    [Fact]
    public void Reset_Restores_Full_Duration_And_Idle()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        clock.Advance(TimeSpan.FromMinutes(10));
        engine.Reset();

        var snap = engine.Snapshot;
        Assert.Equal(TimerState.Idle, snap.State);
        Assert.Equal(Focus, snap.Remaining);
        Assert.Equal(PomodoroPhase.Focus, snap.Phase);
    }

    [Fact]
    public void NaturalCompletion_Fires_Event_And_Moves_To_ShortBreak()
    {
        var (engine, clock, _) = Create(autoStart: false);
        var log = new Collector(); log.Attach(engine);

        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260)); // > 1 Tick-Periode
        engine.TickNow();

        Assert.Single(log.Completed);
        var e = log.Completed[0];
        Assert.Equal(PomodoroPhase.Focus, e.Phase);
        Assert.True(e.Natural);
        Assert.Equal(Focus, e.Elapsed);

        var snap = engine.Snapshot;
        Assert.Equal(TimerState.Idle, snap.State);
        Assert.Equal(PomodoroPhase.ShortBreak, snap.Phase);
        Assert.Equal(ShortBreak, snap.Remaining);
        Assert.Equal(1, snap.FocusesInCycle);
    }

    [Fact]
    public void NaturalCompletion_WithAutoStart_Starts_NextPhase_Immediately()
    {
        var (engine, clock, _) = Create(autoStart: true);
        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
        engine.TickNow();

        var snap = engine.Snapshot;
        Assert.Equal(TimerState.Running, snap.State);
        Assert.Equal(PomodoroPhase.ShortBreak, snap.Phase);
        Assert.Equal(ShortBreak, snap.Remaining);
    }

    [Fact]
    public void Cycle_SwitchesToLongBreak_AfterConfiguredFocuses_And_Resets()
    {
        var (engine, clock, _) = Create(autoStart: true, beforeLong: 4);
        var log = new Collector(); log.Attach(engine);

        engine.Start();
        for (int i = 0; i < 4; i++)
        {
            // Fokusphase durchlaufen lassen
            Assert.Equal(PomodoroPhase.Focus, engine.Snapshot.Phase);
            clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
            engine.TickNow();

            if (i < 3)
            {
                // dazwischengeschaltete Kurze Pause durchlaufen lassen
                Assert.Equal(PomodoroPhase.ShortBreak, engine.Snapshot.Phase);
                clock.Advance(ShortBreak + TimeSpan.FromMilliseconds(260));
                engine.TickNow();
            }
        }

        var snap = engine.Snapshot;
        Assert.Equal(PomodoroPhase.LongBreak, snap.Phase);
        Assert.Equal(TimerState.Running, snap.State);

        // Lange Pause durchlaufen lassen → Zyklus zurückgesetzt, Fokus läuft
        clock.Advance(LongBreak + TimeSpan.FromMilliseconds(260));
        engine.TickNow();
        snap = engine.Snapshot;
        Assert.Equal(PomodoroPhase.Focus, snap.Phase);
        Assert.Equal(0, snap.FocusesInCycle);

        Assert.Equal(8, log.Completed.Count); // 4 Fokus + 3 Kurzpausen + 1 Langpause
    }

    [Fact]
    public void AfterFourthFocus_LongBreakIs_Suggested_Not_Started()
    {
        var (engine, clock, _) = Create(autoStart: false, beforeLong: 4);

        // Drei komplette Fokus+Pause-Zyklen
        for (int i = 0; i < 3; i++)
        {
            engine.Start();
            clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
            engine.TickNow();
            engine.Start();
            clock.Advance(ShortBreak + TimeSpan.FromMilliseconds(260));
            engine.TickNow();
        }

        // Vierte Fokusphase
        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
        engine.TickNow();

        var final = engine.Snapshot;
        Assert.Equal(PomodoroPhase.LongBreak, final.Phase);
        Assert.Equal(TimerState.Idle, final.State);
        Assert.Equal(4, final.FocusesInCycle);
    }

    [Fact]
    public void Skip_EndsPhase_WithoutCredit_And_Advances()
    {
        var (engine, clock, _) = Create(autoStart: false);
        var log = new Collector(); log.Attach(engine);

        engine.Start();
        clock.Advance(TimeSpan.FromMinutes(10));
        engine.Skip();

        Assert.Single(log.Completed);
        Assert.False(log.Completed[0].Natural);
        Assert.Equal(TimeSpan.FromMinutes(10), log.Completed[0].Elapsed);

        var snap = engine.Snapshot;
        Assert.Equal(PomodoroPhase.ShortBreak, snap.Phase);
        Assert.Equal(0, snap.FocusesInCycle); // kein Credit
        Assert.Equal(ShortBreak, snap.Remaining);
    }

    [Fact]
    public void SkipLongBreak_ResetsCycle()
    {
        var (engine, clock, _) = Create(autoStart: true, beforeLong: 2);
        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
        engine.TickNow();
        clock.Advance(ShortBreak + TimeSpan.FromMilliseconds(260));
        engine.TickNow();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
        engine.TickNow();
        Assert.Equal(PomodoroPhase.LongBreak, engine.Snapshot.Phase);

        engine.Skip();
        var snap = engine.Snapshot;
        Assert.Equal(PomodoroPhase.Focus, snap.Phase);
        Assert.Equal(0, snap.FocusesInCycle);
    }

    [Fact]
    public void ClockRollback_Does_Not_Affect_Timer()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        clock.Advance(TimeSpan.FromSeconds(10));

        clock.ShiftWallClock(TimeSpan.FromHours(-3)); // Systemzeit zurückgestellt
        clock.Advance(TimeSpan.FromSeconds(5));

        // monoton: 15 s verstrichen → Rest 24:45 (Wall wäre 3 h länger)
        Assert.Equal(Focus - TimeSpan.FromSeconds(15), engine.Snapshot.Remaining);
    }

    [Fact]
    public void ClockForward_Accelerates_Timer_RealTimeSemantics()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        clock.Advance(TimeSpan.FromSeconds(10));

        clock.ShiftWallClock(TimeSpan.FromMinutes(10)); // Systemzeit nach vorn
        clock.Advance(TimeSpan.FromSeconds(10));

        // wall: 25:00 - 10:20 = 14:40  <  mono: 24:40
        Assert.Equal(Focus - TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(20), engine.Snapshot.Remaining);
    }

    [Fact]
    public void Sleep_WallClockKeepsRunning_PhaseCompletesDuringSleep()
    {
        var (engine, clock, _) = Create(autoStart: false);
        var log = new Collector(); log.Attach(engine);

        engine.Start();
        clock.Advance(TimeSpan.FromMinutes(5));
        clock.SimulateSleep(TimeSpan.FromMinutes(30)); // mono friert, wall +30 min
        engine.TickNow();

        // wallRemaining = 25 - 35 < 0 → Phase beendet, obwohl monoton erst 5 min liefen
        Assert.Single(log.Completed);
        Assert.True(log.Completed[0].Natural);
        Assert.Equal(PomodoroPhase.ShortBreak, engine.Snapshot.Phase);
        Assert.Equal(TimerState.Idle, engine.Snapshot.State);
    }

    [Fact]
    public void SwitchTo_ChangesPhase_Immediately_WhileRunning()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        clock.Advance(TimeSpan.FromMinutes(3));

        engine.SwitchTo(PomodoroPhase.ShortBreak);

        var snap = engine.Snapshot;
        Assert.Equal(PomodoroPhase.ShortBreak, snap.Phase);
        Assert.Equal(TimerState.Running, snap.State);
        Assert.Equal(ShortBreak, snap.Remaining);
    }

    [Fact]
    public void SwitchTo_WhileIdle_KeepsIdle_WithNewDuration()
    {
        var (engine, _, _) = Create();
        engine.SwitchTo(PomodoroPhase.LongBreak);

        var snap = engine.Snapshot;
        Assert.Equal(PomodoroPhase.LongBreak, snap.Phase);
        Assert.Equal(TimerState.Idle, snap.State);
        Assert.Equal(LongBreak, snap.Remaining);
    }

    [Fact]
    public void SwitchToFocus_WithPendingLongBreak_ResetsCycle()
    {
        var (engine, clock, _) = Create(autoStart: false, beforeLong: 2);

        // Fokus 1 + Pause
        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
        engine.TickNow();
        engine.Start();
        clock.Advance(ShortBreak + TimeSpan.FromMilliseconds(260));
        engine.TickNow();

        // Fokus 2 → Zähler = 2 = Grenzwert → Langpause "ausstehend"
        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260));
        engine.TickNow();
        Assert.Equal(PomodoroPhase.LongBreak, engine.Snapshot.Phase);
        Assert.Equal(2, engine.Snapshot.FocusesInCycle);

        // Manueller Fokus-Start statt Langpause → neuer Zyklus
        engine.SwitchTo(PomodoroPhase.Focus);
        Assert.Equal(0, engine.Snapshot.FocusesInCycle);
        Assert.Equal(PomodoroPhase.Focus, engine.Snapshot.Phase);
        Assert.Equal(TimerState.Idle, engine.Snapshot.State);
    }

    [Fact]
    public void SwitchToFocus_MidCycle_KeepsCounter()
    {
        var (engine, clock, _) = Create(autoStart: true);
        engine.Start();
        clock.Advance(Focus + TimeSpan.FromMilliseconds(260)); // Zyklus = 1, ShortBreak läuft
        engine.TickNow();
        clock.Advance(ShortBreak + TimeSpan.FromMilliseconds(260)); // Fokus läuft
        engine.TickNow();

        // Manueller Fokus-Wechsel während des Zyklus: Zähler bleibt 1 (keine ausstehende Langpause)
        engine.SwitchTo(PomodoroPhase.ShortBreak);
        engine.SwitchTo(PomodoroPhase.Focus);
        Assert.Equal(1, engine.Snapshot.FocusesInCycle);
    }

    [Fact]
    public void ApplySettings_WhileIdle_UpdatesDisplayedDuration()
    {
        var (engine, _, _) = Create();
        engine.ApplySettings(new AppSettings { FocusMinutes = 30 });
        Assert.Equal(TimeSpan.FromMinutes(30), engine.Snapshot.Remaining);
    }

    [Fact]
    public void ApplySettings_WhileRunning_KeepsInProgressPhase()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        clock.Advance(TimeSpan.FromMinutes(5));

        engine.ApplySettings(new AppSettings { FocusMinutes = 30 });
        var snap = engine.Snapshot;
        Assert.Equal(Focus - TimeSpan.FromMinutes(5), snap.Remaining); // alte 25-min-Phase
        Assert.Equal(Focus, snap.PhaseDuration);
    }

    [Fact]
    public void StateChanged_Fires_OnTransitions()
    {
        var (engine, clock, _) = Create();
        int count = 0;
        engine.StateChanged += (_, _) => count++;

        engine.Start();
        engine.Pause();
        engine.Resume();
        engine.Skip();

        Assert.True(count >= 4, $"State-Channels >= 4 erwartet, war {count}");
    }

    [Fact]
    public void SetFocusesInCycle_SeedsPersistentProgress()
    {
        var (engine, _, _) = Create(beforeLong: 4);
        engine.SetFocusesInCycle(2);
        Assert.Equal(2, engine.Snapshot.FocusesInCycle);
    }

    [Fact]
    public void SetFocusesInCycle_Clamps_ToCycleLength()
    {
        var (engine, _, _) = Create(beforeLong: 4);
        engine.SetFocusesInCycle(99);
        Assert.Equal(4, engine.Snapshot.FocusesInCycle);

        engine.SetFocusesInCycle(-5);
        Assert.Equal(0, engine.Snapshot.FocusesInCycle);
    }

    [Fact]
    public void Dispose_StopsTickTimer()
    {
        var (engine, clock, _) = Create();
        engine.Start();
        engine.Dispose();

        clock.Advance(Focus + TimeSpan.FromMinutes(5));
        // Kein Fehlevent mehr, Snapshot stabil
        _ = engine.Snapshot;
    }
}
