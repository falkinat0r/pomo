using Pomodoro.Core.Models;
using Pomodoro.Core.Time;

namespace Pomodoro.Core;

/// <summary>Immutable Momentaufnahme des Timers (thread-sicher aus der Engine lesbar).</summary>
public readonly record struct TimerSnapshot(
    TimerState State,
    PomodoroPhase Phase,
    TimeSpan Remaining,
    TimeSpan PhaseDuration,
    int FocusesInCycle,
    int FocusesBeforeLongBreak);

/// <summary>Argumente für <see cref="TimerEngine.PhaseCompleted"/>.</summary>
public sealed class PhaseCompletedEventArgs : EventArgs
{
    public PomodoroPhase Phase { get; }
    /// <summary>true, wenn die Phase ihre volle Dauer gelaufen ist; false bei manuellem Überspringen.</summary>
    public bool Natural { get; }
    public TimeSpan Elapsed { get; }

    internal PhaseCompletedEventArgs(PomodoroPhase phase, bool natural, TimeSpan elapsed)
    {
        Phase = phase;
        Natural = natural;
        Elapsed = elapsed;
    }
}

/// <summary>
/// Deadline-basierter Pomodoro-Timer.
///
/// Zeitbasis: Beim Start werden zwei Deadlines gesetzt – eine monoton
/// (QueryPerformanceCounter) und eine auf Wall-Clock-Basis (UTC). Die verbleibende
/// Zeit ist stets <c>min(monotonRest, wallRest)</c>. Daraus folgt:
/// <list type="bullet">
/// <item>Standby/Sleep: Die monote Uhr friert, die Wall-Clock läuft weiter –
/// verstrichene Realzeit zählt, die Phase kann während des Sleeps enden.</item>
/// <item>Systemzeit zurückgestellt: Wall-Rest wird größer – der monotonere Wert
/// wird verwendet, der Timer ist unbeeinflusst.</item>
/// <item>Systemzeit nach vorn: Wall-Rest wird kleiner – die Phase endet entsprechend
/// (Realzeit-Semantik, bewusst dokumentiert).</item>
/// </list>
///
/// Die Engine ist UI-frei und vollständig gegen eine injizierte
/// <see cref="ITimeSource"/> testbar. Ein interner <see cref="System.Threading.Timer"/>
/// (250 ms) prüft die Deadline nur, solange der Timer läuft – im Idle- und
/// Pause-Modus verursacht die Engine keine messbare CPU-Last.
/// </summary>
public sealed class TimerEngine : IDisposable
{
    private readonly ITimeSource _clock;
    private readonly object _gate = new();
    private readonly TimeSpan TickPeriod = TimeSpan.FromMilliseconds(250);

    private System.Threading.Timer? _tickTimer;
    private AppSettings _settings;

    private TimerState _state = TimerState.Idle;
    private PomodoroPhase _phase = PomodoroPhase.Focus;
    private int _focusesInCycle;
    private TimeSpan _remaining;

    /// <summary>Dauer der aktuellen Phase, fixiert beim Phasenstart (Settings-Änderungen wirken erst ab der nächsten Phase).</summary>
    private TimeSpan _phaseDuration;

    // Deadline, nur gültig im Laufmodus
    private long _deadlineMono;
    private DateTime _deadlineUtc;

    /// <summary>Fokusphasen im aktuellen Zyklus (Persistenz liegt beim Host, z. B. SessionStats).</summary>
    public TimerSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                if (_state == TimerState.Running)
                    _remaining = ComputeRemainingLocked();
                return new TimerSnapshot(
                    _state, _phase, _remaining,
                    _phaseDuration, _focusesInCycle, _settings.FocusesBeforeLongBreak);
            }
        }
    }

    /// <summary>Phase abgeschlossen (natürlich oder per Skip).</summary>
    public event EventHandler<PhaseCompletedEventArgs>? PhaseCompleted;

    /// <summary>Änderung des Zustands – dient der UI als Auslöser, den Snapshot neu zu lesen.</summary>
    public event EventHandler<TimerSnapshot>? StateChanged;

    public TimerEngine(AppSettings settings, ITimeSource? clock = null)
    {
        _settings = settings?.Normalize() ?? AppSettings.CreateDefault();
        _clock = clock ?? new SystemTimeSource();
        _phaseDuration = _settings.DurationOf(_phase);
        _remaining = _phaseDuration;
    }

    /// <summary>Trägt neue Einstellungen ein. Läuft der Timer, gilt die Änderung für die nächste Phase;
    /// im Idle-Modus wird die angezeigte Dauer sofort aktualisiert.</summary>
    public void ApplySettings(AppSettings settings)
    {
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        lock (_gate)
        {
            _settings = settings.Normalize();
            if (_state == TimerState.Idle)
            {
                _phaseDuration = _settings.DurationOf(_phase);
                _remaining = _phaseDuration;
            }
            RaiseStateChangedLocked();
        }
    }

    public bool IsRunning { get { lock (_gate) return _state == TimerState.Running; } }

    /// <summary>Startet den Timer für die aktuelle Phase (vollständig, wenn Idle).</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_state == TimerState.Running) return;
            if (_state == TimerState.Paused)
            {
                BeginRunningLocked();
                return;
            }
            _phaseDuration = _settings.DurationOf(_phase);
            _remaining = _phaseDuration;
            BeginRunningLocked();
        }
    }

    /// <summary>Alias für Start aus dem Idle-Zustand (frisch, volle Phasendauer).</summary>
    public void StartFresh()
    {
        lock (_gate)
        {
            _phaseDuration = _settings.DurationOf(_phase);
            _remaining = _phaseDuration;
            BeginRunningLocked();
        }
    }

    /// <summary>Setzt die Phase und startet sie; die Dauer wird aus den Einstellungen übernommen.</summary>
    public void StartPhase(PomodoroPhase phase)
    {
        lock (_gate)
        {
            _phase = phase;
            if (phase == PomodoroPhase.Focus && _focusesInCycle >= _settings.FocusesBeforeLongBreak)
                _focusesInCycle = 0; // manueller Fokus-Start nach ausstehender Langpause = neuer Zyklus
            _phaseDuration = _settings.DurationOf(phase);
            _remaining = _phaseDuration;
            BeginRunningLocked();
        }
    }

    /// <summary>
    /// Manueller Wechsel in die Phase: Der Timer wird für die neue Phase frisch gesetzt.
    /// Läuft er, startet die neue Phase sofort; im Idle-/Pause-Modus bleibt der jeweilige Zustand.
    /// Ein Wechsel in den Fokus beginnt einen neuen Zyklus, wenn die lange Pause aussteht
    /// (Zähler hat die Konfigurationsgrenze erreicht); sonst bleibt der Zähler erhalten.
    /// </summary>
    public void SwitchTo(PomodoroPhase phase)
    {
        bool wasRunning;
        lock (_gate)
        {
            if (phase == _phase)
                return;

            wasRunning = _state == TimerState.Running;
            _phase = phase;
            if (phase == PomodoroPhase.Focus)
            {
                // Manueller Fokus-Start: bei ausstehender Langpause beginnt ein neuer Zyklus.
                if (_focusesInCycle >= _settings.FocusesBeforeLongBreak)
                    _focusesInCycle = 0;
            }
            _phaseDuration = _settings.DurationOf(phase);
            _remaining = _phaseDuration;

            if (wasRunning)
                BeginRunningLocked();
            else
                RaiseStateChangedLocked();
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (_state != TimerState.Running) return;
            _remaining = ComputeRemainingLocked();
            _state = TimerState.Paused;
            StopTickTimerLocked();
            RaiseStateChangedLocked();
        }
    }

    public void Resume() => Start();

    /// <summary>Setzt die aktuelle Phase auf ihre volle Dauer und in den Idle-Modus.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            StopTickTimerLocked();
            _state = TimerState.Idle;
            _phaseDuration = _settings.DurationOf(_phase);
            _remaining = _phaseDuration;
            RaiseStateChangedLocked();
        }
    }

    /// <summary>
    /// Springt die aktuelle Phase überspringend (ohne Statistik-Credit) über und
    /// wechselt in die nächste Phase des Zyklus.
    /// </summary>
    public void Skip()
    {
        AdvancePhase(natural: false);
    }

    /// <summary>Zwangsrückgabe an Idle (z. B. beim Beenden) ohne Abschlussereignis.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            StopTickTimerLocked();
            _state = TimerState.Idle;
            RaiseStateChangedLocked();
        }
    }

    /// <summary>
    /// Initialisiert den Zyklusfortschritt beim App-Start (aus der persistierten Statistik).
    /// Der Wert wird an die konfigurierte Zykluslänge geklemmt.
    /// </summary>
    public void SetFocusesInCycle(int focusesInCycle)
    {
        lock (_gate)
        {
            _focusesInCycle = Math.Clamp(focusesInCycle, 0, _settings.FocusesBeforeLongBreak);
            RaiseStateChangedLocked();
        }
    }

    /// <summary>
    /// Prüft sofort die Deadline (unabhängig vom internen 250-ms-Takt).
    /// Wird z. B. nach dem Aufwachen aus dem Windows-Sleep aufgerufen, damit ein
    /// während des Sleeps abgelaufenes Zeitlimit sofort abgearbeitet wird.
    /// </summary>
    public void TickNow() => OnTick(null);

    public void Dispose()
    {
        lock (_gate)
        {
            StopTickTimerLocked();
        }
    }

    // ------------------------------------------------------------------
    //  Interne Logik (nur unter _gate)
    // ------------------------------------------------------------------

    private void BeginRunningLocked()
    {
        _state = TimerState.Running;
        _deadlineMono = _clock.MonotonicTicks + ToClockTicks(_remaining);
        _deadlineUtc = _clock.UtcNow.Add(_remaining);
        StartTickTimerLocked();
        RaiseStateChangedLocked();
    }

    private void StartTickTimerLocked()
    {
        StopTickTimerLocked();
        _tickTimer = new System.Threading.Timer(OnTick, null, TickPeriod, TickPeriod);
    }

    private void StopTickTimerLocked()
    {
        _tickTimer?.Dispose();
        _tickTimer = null;
    }

    private void OnTick(object? _)
    {
        PhaseCompletedEventArgs? completed = null;
        TimerSnapshot snapshot;
        bool stateChanged = false;

        lock (_gate)
        {
            if (_state != TimerState.Running)
            {
                snapshot = LockedSnapshot();
            }
            else
            {
                var remaining = ComputeRemainingLocked();
                stateChanged = true;
                if (remaining <= TimeSpan.Zero)
                {
                    completed = CompletePhaseLocked(natural: true);
                }
                else
                {
                    _remaining = remaining;
                }
                snapshot = LockedSnapshot();
            }
        }

        if (completed is not null)
            PhaseCompleted?.Invoke(this, completed);
        if (stateChanged)
            StateChanged?.Invoke(this, snapshot);
    }

    /// <summary>monotoner Rest und Wall-Rest, das Minimum gewinnt.</summary>
    private TimeSpan ComputeRemainingLocked()
    {
        var monoRemaining = FromClockTicks(_deadlineMono - _clock.MonotonicTicks);
        var wallRemaining = _deadlineUtc - _clock.UtcNow;
        return monoRemaining < wallRemaining ? monoRemaining : wallRemaining;
    }

    /// <summary>TimeSpan → Ticks der (injizierten) monotonen Uhr.</summary>
    private long ToClockTicks(TimeSpan ts) =>
        (long)(ts.TotalSeconds * _clock.MonotonicFrequency);

    /// <summary>Ticks der monotonen Uhr → TimeSpan.</summary>
    private TimeSpan FromClockTicks(long ticks) =>
        TimeSpan.FromSeconds((double)ticks / _clock.MonotonicFrequency);

    /// <summary>
    /// Beendet die aktuelle Phase und bereitet die nächste vor.
    /// Bei <paramref name="natural"/> = false (Skip) gibt es keinen Zyklus-Credit.
    /// </summary>
    private PhaseCompletedEventArgs CompletePhaseLocked(bool natural)
    {
        var elapsed = _phaseDuration - ComputeRemainingLocked();
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        if (elapsed > _phaseDuration) elapsed = _phaseDuration;

        var finished = _phase;

        if (finished == PomodoroPhase.Focus)
        {
            if (natural) _focusesInCycle++;
            var next = _focusesInCycle >= _settings.FocusesBeforeLongBreak
                ? PomodoroPhase.LongBreak
                : PomodoroPhase.ShortBreak;
            EnterPhaseLocked(next);
        }
        else if (finished == PomodoroPhase.ShortBreak)
        {
            EnterPhaseLocked(PomodoroPhase.Focus);
        }
        else // LongBreak
        {
            _focusesInCycle = 0;
            EnterPhaseLocked(PomodoroPhase.Focus);
        }

        return new PhaseCompletedEventArgs(finished, natural, elapsed);
    }

    private void EnterPhaseLocked(PomodoroPhase next)
    {
        _phase = next;
        _phaseDuration = _settings.DurationOf(next);
        _remaining = _phaseDuration;

        if (_settings.AutoStartNextPhase)
        {
            BeginRunningLocked();
        }
        else
        {
            _state = TimerState.Idle;
            StopTickTimerLocked();
            RaiseStateChangedLocked();
        }
    }

    private void AdvancePhase(bool natural)
    {
        PhaseCompletedEventArgs? completed = null;
        lock (_gate)
        {
            if (_state == TimerState.Idle)
                return;
            completed = CompletePhaseLocked(natural);
        }
        if (completed is not null)
            PhaseCompleted?.Invoke(this, completed);
    }

    private TimerSnapshot LockedSnapshot() => new(
        _state, _phase, _remaining,
        _settings.DurationOf(_phase), _focusesInCycle, _settings.FocusesBeforeLongBreak);

    private void RaiseStateChangedLocked() => StateChanged?.Invoke(this, LockedSnapshot());
}
