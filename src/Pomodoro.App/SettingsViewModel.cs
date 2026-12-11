using ThemeMode = Pomodoro.Core.Models.ThemeMode;
using Pomodoro.Core.Models;
using Pomodoro.App.ViewModels;

namespace Pomodoro.App;

/// <summary>
/// ViewModel des Einstellungsdialogs. Arbeitet auf einer Kopie der Einstellungen;
/// erst bei "Speichern" wird normalisiert und persistiert.
/// </summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings _working;
    private readonly Action<AppSettings> _onSave;

    public SettingsViewModel(AppSettings source, Action<AppSettings> onSave)
    {
        _working = Clone(source);
        _onSave = onSave;

        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(() => DialogResult = false);
    }

    public bool? DialogResult { get; private set; }

    public int FocusMinutes
    {
        get => _working.FocusMinutes;
        set { _working.FocusMinutes = value; OnPropertyChanged(nameof(FocusMinutes)); }
    }

    public int ShortBreakMinutes
    {
        get => _working.ShortBreakMinutes;
        set { _working.ShortBreakMinutes = value; OnPropertyChanged(nameof(ShortBreakMinutes)); }
    }

    public int LongBreakMinutes
    {
        get => _working.LongBreakMinutes;
        set { _working.LongBreakMinutes = value; OnPropertyChanged(nameof(LongBreakMinutes)); }
    }

    public int FocusesBeforeLongBreak
    {
        get => _working.FocusesBeforeLongBreak;
        set { _working.FocusesBeforeLongBreak = value; OnPropertyChanged(nameof(FocusesBeforeLongBreak)); }
    }

    public bool AutoStartNextPhase
    {
        get => _working.AutoStartNextPhase;
        set { _working.AutoStartNextPhase = value; OnPropertyChanged(nameof(AutoStartNextPhase)); }
    }

    public bool SoundEnabled
    {
        get => _working.SoundEnabled;
        set { _working.SoundEnabled = value; OnPropertyChanged(nameof(SoundEnabled)); }
    }

    public bool DesktopNotificationsEnabled
    {
        get => _working.DesktopNotificationsEnabled;
        set { _working.DesktopNotificationsEnabled = value; OnPropertyChanged(nameof(DesktopNotificationsEnabled)); }
    }

    public bool MinimizeToTray
    {
        get => _working.MinimizeToTray;
        set { _working.MinimizeToTray = value; OnPropertyChanged(nameof(MinimizeToTray)); }
    }

    public bool AlwaysOnTop
    {
        get => _working.AlwaysOnTop;
        set { _working.AlwaysOnTop = value; OnPropertyChanged(nameof(AlwaysOnTop)); }
    }

    public CloseBehavior CloseBehavior
    {
        get => _working.CloseBehavior;
        set { _working.CloseBehavior = value; OnPropertyChanged(nameof(CloseBehavior)); }
    }

    public ThemeMode Theme
    {
        get => _working.Theme;
        set { _working.Theme = value; OnPropertyChanged(nameof(Theme)); }
    }

    public string FocusRangeHint => $"1–{AppSettings.FocusMinutesMax} Min";
    public string ShortBreakRangeHint => $"1–{AppSettings.ShortBreakMinutesMax} Min";
    public string LongBreakRangeHint => $"1–{AppSettings.LongBreakMinutesMax} Min";
    public string CycleRangeHint => $"1–{AppSettings.FocusesBeforeLongBreakMax} Phasen";

    public RelayCommand SaveCommand { get; }
    public RelayCommand CancelCommand { get; }

    private void Save()
    {
        _working.Normalize();
        DialogResult = true;
        _onSave(_working);
    }

    private static AppSettings Clone(AppSettings s) => new()
    {
        FocusMinutes = s.FocusMinutes,
        ShortBreakMinutes = s.ShortBreakMinutes,
        LongBreakMinutes = s.LongBreakMinutes,
        FocusesBeforeLongBreak = s.FocusesBeforeLongBreak,
        AutoStartNextPhase = s.AutoStartNextPhase,
        SoundEnabled = s.SoundEnabled,
        DesktopNotificationsEnabled = s.DesktopNotificationsEnabled,
        MinimizeToTray = s.MinimizeToTray,
        CloseBehavior = s.CloseBehavior,
        AlwaysOnTop = s.AlwaysOnTop,
        Theme = s.Theme,
    };
}
