using System.Windows.Media;
using System.Windows.Threading;
using Pomodoro.App.Services;
using Pomodoro.App.ViewModels;
using Pomodoro.Core;
using Pomodoro.Core.Models;

namespace Pomodoro.App;

public enum DotState
{
    Completed,
    Current,
    Upcoming,
}

/// <summary>
/// Zentrale ViewModel des Haupt-/Mini-Fensters.
/// Engine-Ereignisse (Thread-Pool) werden über den Dispatcher auf den UI-Thread marshalled;
/// UI-Refresh über einen 100-ms-DispatcherTimer (Property-Set mit Equality-Check → geringe Last).
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    // Geometrie des Fortschritts-Rings: 220 px, Strich 12 px → Radius 104
    private const double RingSize = 220;
    private const double RingStroke = 12;
    private static readonly double RingCircumference = 2 * Math.PI * (RingSize - RingStroke) / 2;

    private readonly TimerEngine _engine;
    private readonly SettingsService _settingsService;
    private readonly SessionStatsService _stats;
    private readonly NotificationService _notifications;
    private readonly SoundService _sound;
    private readonly IAppHost _host;
    private readonly DispatcherTimer _uiTimer;
    private readonly DispatcherTimer _bannerTimer;

    private AppSettings _settings;
    private string? _lastTrayTooltip;
    private int _lastTraySecond = -1;

    /// <summary>Für den Tray-Service (von der App gellesen).</summary>
    public bool IsRunning { get; private set; }
    public string TrayTooltip { get; private set; } = "Pomodoro";

    public MainViewModel(
        TimerEngine engine,
        SettingsService settingsService,
        SessionStatsService stats,
        NotificationService notifications,
        SoundService sound,
        IAppHost host,
        AppSettings settings)
    {
        _engine = engine;
        _settingsService = settingsService;
        _stats = stats;
        _notifications = notifications;
        _sound = sound;
        _host = host;
        _settings = settings;

        _engine.StateChanged += OnEngineStateChanged;
        _engine.PhaseCompleted += OnPhaseCompleted;

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _uiTimer.Tick += OnUiTick;
        _uiTimer.Start();

        _bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _bannerTimer.Tick += (_, _) =>
        {
            BannerText = null;
            _bannerTimer.Stop();
        };

        StartPauseCommand = new RelayCommand(ToggleStartPause);
        ResetCommand = new RelayCommand(() => _engine.Reset());
        SkipCommand = new RelayCommand(() => _engine.Skip());
        MiniModeCommand = new RelayCommand(() => _host.ToggleMiniMode());
        OpenSettingsCommand = new RelayCommand(() => _host.OpenSettings());

        RefreshDisplay();
    }

    // ----------------------------------------------------------------
    //  Anzeigeeigenschaften (Backing-Fields für den Set()-Equality-Check)
    // ----------------------------------------------------------------

    private string _timeText = "--:--";
    private string _phaseLabel = "Fokus";
    private Brush _phaseAccent = Brushes.Gray;
    private Brush _segmentHighlight = Brushes.Transparent;
    private bool _isFocusSelected = true;
    private bool _isShortBreakSelected;
    private bool _isLongBreakSelected;
    private string _primaryButtonText = "Start";
    private IReadOnlyList<DotState> _cycleDots = Array.Empty<DotState>();
    private string _todayText = string.Empty;
    private string? _bannerText;
    private string _playPauseGlyph = "\uE768";

    public string TimeText { get => _timeText; private set => Set(ref _timeText, value); }
    public string PhaseLabel { get => _phaseLabel; private set => Set(ref _phaseLabel, value); }
    public Brush PhaseAccent { get => _phaseAccent; private set => Set(ref _phaseAccent, value); }
    public Brush SegmentHighlight { get => _segmentHighlight; private set => Set(ref _segmentHighlight, value); }
    public bool IsFocusSelected { get => _isFocusSelected; private set => Set(ref _isFocusSelected, value); }
    public bool IsShortBreakSelected { get => _isShortBreakSelected; private set => Set(ref _isShortBreakSelected, value); }
    public bool IsLongBreakSelected { get => _isLongBreakSelected; private set => Set(ref _isLongBreakSelected, value); }
    public string PrimaryButtonText { get => _primaryButtonText; private set => Set(ref _primaryButtonText, value); }
    public IReadOnlyList<DotState> CycleDots { get => _cycleDots; private set => Set(ref _cycleDots, value); }
    public string TodayText { get => _todayText; private set => Set(ref _todayText, value); }
    public string? BannerText { get => _bannerText; private set => Set(ref _bannerText, value); }

    /// <summary>Play-/Pause-Glyph (Segoe Fluent Icons) für den Mini-Modus.</summary>
    public string PlayPauseGlyph { get => _playPauseGlyph; private set => Set(ref _playPauseGlyph, value); }

    /// <summary>StrokeDashArray des Fortschritts-Rings (im Ort aktualisiert).</summary>
    public DoubleCollection RingDashArray { get; } = new();

    public AppSettings Settings => _settings;

    /// <summary>Topmost-Verbindung für Haupt-/Mini-Fenster.</summary>
    public bool AlwaysOnTop => _settings.AlwaysOnTop;

    // ----------------------------------------------------------------
    //  Commands
    // ----------------------------------------------------------------

    public RelayCommand StartPauseCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand SkipCommand { get; }
    public RelayCommand MiniModeCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }

    // ----------------------------------------------------------------
    //  Logik
    // ----------------------------------------------------------------

    public void ToggleStartPause()
    {
        switch (_engine.Snapshot.State)
        {
            case TimerState.Running:
                _engine.Pause();
                break;
            case TimerState.Paused:
                _engine.Resume();
                break;
            default:
                _engine.Start();
                break;
        }
    }

    /// <summary>Vom Phasen-Segment (RadioButton.Checked) aufgerufen.</summary>
    public void SelectPhase(PomodoroPhase phase)
    {
        if (phase == _engine.Snapshot.Phase)
            return;
        _engine.SwitchTo(phase);
    }

    /// <summary>Einstellungen gespeichert → Engine synchronisieren.</summary>
    public void OnSettingsChanged(AppSettings settings)
    {
        _settings = settings;
        _engine.ApplySettings(settings);
        OnPropertyChanged(nameof(AlwaysOnTop));
        RefreshDisplay();
    }

    // ----------------------------------------------------------------
    //  Engine-Ereignisse (Thread-übergreifend → Dispatcher)
    // ----------------------------------------------------------------

    private void OnEngineStateChanged(object? sender, TimerSnapshot snapshot)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(RefreshDisplay);
    }

    private void OnPhaseCompleted(object? sender, PhaseCompletedEventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => HandlePhaseCompleted(e));
    }

    private void HandlePhaseCompleted(PhaseCompletedEventArgs e)
    {
        var after = _engine.Snapshot;

        if (e.Phase == PomodoroPhase.Focus && e.Natural)
            _stats.RecordFocusCompletion(e.Elapsed);
        _stats.SetCycleProgress(after.FocusesInCycle);

        var (title, body) = BuildNotificationText(e, after);

        if (_settings.SoundEnabled)
        {
            if (e.Phase == PomodoroPhase.Focus)
                _sound.PlayFocusEnd();
            else
                _sound.PlayBreakEnd();
        }

        if (_settings.DesktopNotificationsEnabled)
        {
            _notifications.ShowPhaseNotification(title, body, _host.MainWindowHandle);
        }

        ShowBanner(title);
        RefreshDisplay();
        _host.UpdateTray();
    }

    private static (string Title, string Body) BuildNotificationText(PhaseCompletedEventArgs e, TimerSnapshot after)
    {
        return e.Phase switch
        {
            PomodoroPhase.Focus when e.Natural => after.Phase == PomodoroPhase.LongBreak
                ? ("Fokusphase abgeschlossen", "Vier Fokusphasen geschafft – Zeit für eine lange Pause.")
                : ("Fokusphase abgeschlossen", "Zeit für eine kurze Pause."),
            PomodoroPhase.Focus => ("Fokusphase übersprungen", "Die nächste Phase ist bereit."),
            PomodoroPhase.ShortBreak => ("Kurze Pause beendet", "Zeit für den nächsten Fokus."),
            PomodoroPhase.LongBreak => ("Lange Pause beendet", "Ein neuer Zyklus beginnt."),
            _ => ("Pomodoro", "Phase abgeschlossen."),
        };
    }

    private void ShowBanner(string text)
    {
        BannerText = text;
        _bannerTimer.Stop();
        _bannerTimer.Start();
    }

    // ----------------------------------------------------------------
    //  UI-Refresh
    // ----------------------------------------------------------------

    private void OnUiTick(object? sender, EventArgs e)
    {
        RefreshDisplay();
        RefreshTray();
    }

    private void RefreshDisplay()
    {
        var snap = _engine.Snapshot;
        var resources = System.Windows.Application.Current.Resources;
        var accent = (Brush)resources[snap.Phase == PomodoroPhase.Focus ? "AccentBrush" : "AccentBreakBrush"];
        var highlight = (Brush)resources[snap.Phase == PomodoroPhase.Focus ? "AccentSoftBrush" : "AccentBreakSoftBrush"];

        TimeText = FormatTime(snap.Remaining);
        PhaseLabel = snap.Phase switch
        {
            PomodoroPhase.Focus => "Fokus",
            PomodoroPhase.ShortBreak => "Kurze Pause",
            PomodoroPhase.LongBreak => "Lange Pause",
            _ => "Fokus",
        };
        PhaseAccent = accent;
        SegmentHighlight = highlight;
        IsFocusSelected = snap.Phase == PomodoroPhase.Focus;
        IsShortBreakSelected = snap.Phase == PomodoroPhase.ShortBreak;
        IsLongBreakSelected = snap.Phase == PomodoroPhase.LongBreak;
        PrimaryButtonText = snap.State switch
        {
            TimerState.Running => "Pause",
            TimerState.Paused => "Fortsetzen",
            _ => "Start",
        };
        PlayPauseGlyph = snap.State == TimerState.Running ? "\uE769" : "\uE768";
        TodayText = _stats.TodayDisplay;

        UpdateRingDash(snap.Remaining, snap.PhaseDuration);
        UpdateCycleDots(snap.FocusesInCycle, snap.FocusesBeforeLongBreak);
    }

    private void UpdateRingDash(TimeSpan remaining, TimeSpan duration)
    {
        double fraction = duration > TimeSpan.Zero
            ? Math.Clamp(remaining.TotalSeconds / duration.TotalSeconds, 0, 1)
            : 0;

        // WPF misst Striche und Lücken in Vielfachen der Strichstärke.
        double circumference = RingCircumference / RingStroke;
        double dash = circumference * fraction;
        double gap = circumference - dash + 1;

        if (RingDashArray.Count == 0)
        {
            RingDashArray.Add(dash);
            RingDashArray.Add(gap);
        }
        else if (RingDashArray[0] != dash)
        {
            RingDashArray[0] = dash;
            RingDashArray[1] = gap;
        }
    }

    private void UpdateCycleDots(int completed, int beforeLong)
    {
        var dots = new List<DotState>(beforeLong);
        for (int i = 0; i < beforeLong; i++)
        {
            dots.Add(i < completed ? DotState.Completed :
                     i == completed ? DotState.Current : DotState.Upcoming);
        }

        var old = CycleDots;
        bool changed = old.Count != dots.Count;
        if (!changed)
        {
            for (int i = 0; i < old.Count; i++)
            {
                if (old[i] != dots[i])
                {
                    changed = true;
                    break;
                }
            }
        }

        if (changed)
            CycleDots = dots.AsReadOnly();
    }

    private void RefreshTray()
    {
        var snap = _engine.Snapshot;
        var label = snap.State switch
        {
            TimerState.Running => "läuft",
            TimerState.Paused => "pausiert",
            _ => "bereit",
        };

        var tooltip = $"Pomodoro – {FormatTime(snap.Remaining)} ({PhaseLabelText(snap)}, {label})";
        if (tooltip.Length > 63)
            tooltip = tooltip[..63];

        IsRunning = snap.State == TimerState.Running;
        TrayTooltip = tooltip;

        // Nur bei Änderung setzen → spart Window-Messages im Tray
        int second = (int)Math.Max(0, snap.Remaining.TotalSeconds);
        if (second != _lastTraySecond || tooltip != _lastTrayTooltip)
        {
            _lastTraySecond = second;
            _lastTrayTooltip = tooltip;
            _host.UpdateTray();
        }
    }

    private static string PhaseLabelText(TimerSnapshot snap) =>
        snap.Phase switch
        {
            PomodoroPhase.Focus => "Fokus",
            PomodoroPhase.ShortBreak => "Kurzpause",
            PomodoroPhase.LongBreak => "Langpause",
            _ => "Fokus",
        };

    internal static string FormatTime(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        int totalSeconds = (int)Math.Ceiling(t.TotalSeconds);
        int h = totalSeconds / 3600;
        int m = (totalSeconds % 3600) / 60;
        int s = totalSeconds % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
    }
}
