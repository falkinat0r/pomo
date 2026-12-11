using Microsoft.Win32;
using Pomodoro.App.Services;
using Pomodoro.App.Views;
using Pomodoro.Core;
using Pomodoro.Core.Models;
using Pomodoro.Core.Platform;

namespace Pomodoro.App;

/// <summary>
/// App-Orchestrator: Single Instance, Theme, Engine, Tray, Fenster.
/// ShutdownMode = OnExplicitShutdown: Das Hauptfenster wird nie "wirklich" geschlossen
/// (Tray-Verhalten), die App endet nur über den Tray-Menüpunkt oder CloseBehavior = Exit.
/// </summary>
public partial class App : System.Windows.Application, IAppHost
{
    public static App? Instance { get; private set; }

    private SingleInstanceGuard? _guard;
    private TimerEngine? _engine;
    private MainViewModel? _viewModel;
    private MainWindow? _mainWindow;
    private MiniWindow? _miniWindow;
    private SettingsWindow? _settingsWindow;
    private TrayService? _tray;
    private NotificationService? _notifications;

    private SettingsService _settingsService = null!;
    private SessionStatsService _statsService = null!;
    private ThemeService _themeService = null!;
    private AppSettings _settings = null!;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        Instance = this;

        // 1) Single Instance: zweiter Start hebt die laufende Instanz hervor und beendet sich.
        SingleInstanceGuard? guard = null;
        if (!SingleInstanceGuard.TryAcquire(out guard) || guard is null)
        {
            Shutdown();
            return;
        }
        _guard = guard;
        guard.ShowRequested += OnShowRequested;

        // 2) Einstellungen + Theme
        _settingsService = new SettingsService();
        _settings = _settingsService.Load();
        _themeService = new ThemeService();
        _themeService.Apply(_settings.Theme);

        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;

        // 3) Statistik + Engine
        _statsService = new SessionStatsService();
        _engine = new TimerEngine(_settings);
        _engine.SetFocusesInCycle(_statsService.Stats.FocusesInCycle);

        // 4) Tray + Benachrichtigungen (Tray zuerst: Balloon-Fallback benötigt das Icon)
        _tray = new TrayService();
        _tray.OpenRequested += (_, _) => ShowMainWindow();
        _tray.StartPauseToggled += (_, _) => _viewModel?.ToggleStartPause();
        _tray.MiniRequested += (_, _) => ToggleMiniMode();
        _tray.SettingsRequested += (_, _) => OpenSettingsWindow();
        _tray.ExitRequested += (_, _) => ExitApplication();
        _notifications = new NotificationService(_tray.BalloonIcon);

        // 5) ViewModel + Hauptfenster
        _viewModel = new MainViewModel(
            _engine, _settingsService, _statsService, _notifications,
            new SoundService(), this, _settings);

        _mainWindow = new MainWindow(_viewModel)
        {
            Topmost = _settings.AlwaysOnTop,
        };
        _mainWindow.Activated += (_, _) => _themeService.RefreshSystem();

        if (!_settings.MinimizeToTray)
        {
            CenterOnPrimaryScreen(_mainWindow);
            _mainWindow.Show();
            BringMainWindowToFront();
        }

        UpdateTray();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _engine?.Dispose();
        _tray?.Dispose();
        _guard?.Dispose();
        base.OnExit(e);
    }

    // ----------------------------------------------------------------
    //  IAppHost
    // ----------------------------------------------------------------

    public IntPtr MainWindowHandle =>
        _mainWindow is null
            ? IntPtr.Zero
            : new System.Windows.Interop.WindowInteropHelper(_mainWindow).EnsureHandle();

    public bool AnyWindowVisible =>
        (_mainWindow is { IsVisible: true }) || (_miniWindow is { IsVisible: true });

    public void UpdateTray()
    {
        if (_tray is null || _engine is null || _viewModel is null) return;
        _tray.SetState(_viewModel.IsRunning, _viewModel.TrayTooltip);
    }

    public void OpenSettings() => OpenSettingsWindow();

    public void ToggleMiniMode()
    {
        if (_miniWindow is { IsVisible: true })
        {
            _miniWindow.Hide();
            ShowMainWindow();
        }
        else
        {
            _mainWindow?.Hide();
            _miniWindow ??= new MiniWindow(_viewModel!);
            _miniWindow.ApplyTopmost(_settings.AlwaysOnTop);
            PlaceMiniWindow();
            _miniWindow.Show();
            _miniWindow.Activate();
        }
    }

    public void CloseMiniShowMain()
    {
        _miniWindow?.Hide();
        ShowMainWindow();
    }

    // ----------------------------------------------------------------
    //  Fensterlogik
    // ----------------------------------------------------------------

    /// <summary>Vom Hauptfenster-Closing aufgerufen (Tray- oder Exit-Verhalten).</summary>
    public void HandleMainWindowClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_settings.CloseBehavior == CloseBehavior.Exit)
        {
            ExitApplication();
            return;
        }

        e.Cancel = true;
        _mainWindow?.Hide();
    }

    private void ShowMainWindow()
    {
        _miniWindow?.Hide();
        if (_mainWindow is { IsVisible: false })
            _mainWindow.Show();
        BringMainWindowToFront();
        _themeService.RefreshSystem();
    }

    private void OnShowRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(ShowMainWindow);
    }

    private void OpenSettingsWindow()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var vm = new SettingsViewModel(_settings, OnSettingsSaved);
        _settingsWindow = new SettingsWindow(vm)
        {
            Owner = _mainWindow is { IsVisible: true } ? _mainWindow : null,
        };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.ShowDialog();
    }

    private void OnSettingsSaved(AppSettings saved)
    {
        _settings = saved;
        _settingsService.Save(saved);
        _viewModel?.OnSettingsChanged(saved);
        _themeService.Apply(saved.Theme);
        _mainWindow?.Topmost = saved.AlwaysOnTop;
        _miniWindow?.ApplyTopmost(saved.AlwaysOnTop);
    }

    private void PlaceMiniWindow()
    {
        if (_miniWindow is null) return;
        var workArea = SystemParameters.WorkArea;
        _miniWindow.Left = workArea.Width - _miniWindow.Width - 24;
        _miniWindow.Top = workArea.Height - _miniWindow.Height - 24;
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        // Nach Wake-up sofort prüfen – Phasenende während des Sleeps wird sofort abgearbeitet.
        if (e.Mode == Microsoft.Win32.PowerModes.Resume)
            Dispatcher.BeginInvoke(() => _engine?.TickNow());
    }

    private void ExitApplication()
    {
        Shutdown();
    }

    // ----------------------------------------------------------------
    //  Fensterplatzierung / Vordergrund
    // ----------------------------------------------------------------

    /// <summary>
    /// Zentriert das Fenster im Arbeitsbereich des primären Monitors.
    /// Bewusst explizit, weil WindowStartupLocation=CenterScreen in
    /// Multi-Monitor-Setups das Fenster auf einen anderen Monitor stellen kann.
    /// </summary>
    private static void CenterOnPrimaryScreen(System.Windows.Window window)
    {
        var workArea = SystemParameters.WorkArea;
        window.Left = workArea.Left + (workArea.Width - window.Width) / 2;
        window.Top = workArea.Top + (workArea.Height - window.Height) / 2;
    }

    /// <summary>
    /// Holt das Hauptfenster zuverlässig in den Vordergrund – auch wenn die App
    /// aus einem Hintergrundkontext gestartet wurde, in dem das normale
    /// SetForegroundWindow am Windows-Foreground-Lock scheitert.
    /// </summary>
    private void BringMainWindowToFront()
    {
        if (_mainWindow is null) return;

        _mainWindow.Activate();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(_mainWindow).EnsureHandle();
        NativeMethods.SetForeground(hwnd);

        // Windows-Foreground-Lock (z. B. wenn die App aus einem
        // Hintergrundkontext gestartet wird): kurz Topmost schalten bringt
        // das Fenster zuverlässig an die Spitze der Z-Order.
        if (!NativeMethods.IsForeground(hwnd))
        {
            bool desired = _settings.AlwaysOnTop;
            _mainWindow.Topmost = true;
            NativeMethods.SetForeground(hwnd);
            _mainWindow.Topmost = desired;
        }
    }
}
