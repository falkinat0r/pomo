using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Pomodoro.App.Services;

namespace Pomodoro.App;

/// <summary>
/// System-Tray-Verwaltung (WinForms NotifyIcon, Teil des Windows-Desktop-SDKs –
/// keine externe Abhängigkeit). Icon wird zur Laufzeit gezeichnet (Markenfarben).
/// Muss auf dem UI-Thread erzeugt werden.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _startPauseItem;
    private IntPtr _iconRunning = IntPtr.Zero;
    private IntPtr _iconPaused = IntPtr.Zero;
    private bool _runningIconActive;

    public event EventHandler? OpenRequested;
    public event EventHandler? StartPauseToggled;
    public event EventHandler? MiniRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;

    /// <summary>Access zum NotifyIcon für Balloon-Fallback-Benachrichtigungen.</summary>
    public NotifyIcon? BalloonIcon => _icon;

    public TrayService()
    {
        _menu = new ContextMenuStrip();

        var openItem = new ToolStripMenuItem("Öffnen");
        openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        _startPauseItem = new ToolStripMenuItem("Start");
        _startPauseItem.Click += (_, _) => StartPauseToggled?.Invoke(this, EventArgs.Empty);

        var miniItem = new ToolStripMenuItem("Mini-Modus");
        miniItem.Click += (_, _) => MiniRequested?.Invoke(this, EventArgs.Empty);

        var settingsItem = new ToolStripMenuItem("Einstellungen");
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);

        var exitItem = new ToolStripMenuItem("Beenden");
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        _menu.Items.Add(openItem);
        _menu.Items.Add(_startPauseItem);
        _menu.Items.Add(miniItem);
        _menu.Items.Add(settingsItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _icon = new NotifyIcon
        {
            ContextMenuStrip = _menu,
            Text = "Pomodoro",
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Setzt Icon-Variante, Tooltip und Menülabel.</summary>
    public void SetState(bool running, string tooltip)
    {
        try
        {
            // NotifyIcon.Text ist auf 63 Zeichen begrenzt
            _icon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;

            if (running != _runningIconActive)
            {
                _runningIconActive = running;
                IntPtr handle = running ? GetOrCreate(ref _iconRunning, true) : GetOrCreate(ref _iconPaused, false);
                using (var icon = Icon.FromHandle(handle))
                {
                    _icon.Icon = (Icon)icon.Clone();
                }
            }

            _startPauseItem.Text = running ? "Pause" : "Start";
        }
        catch
        {
            // Tray ist nie kritisch
        }
    }

    public void ShowBalloon(string title, string body)
    {
        try
        {
            if (_icon.Visible)
                _icon.ShowBalloonTip(5000, title, body, ToolTipIcon.Info);
        }
        catch
        {
            // nie kritisch
        }
    }

    private static IntPtr GetOrCreate(ref IntPtr cached, bool running)
    {
        if (cached != IntPtr.Zero)
            return cached;
        cached = RenderGlyph(running);
        return cached;
    }

    /// <summary>Zeichnet das Tray-Glyph: Ring + Zeiger auf 12 Uhr (Türkis aktiv, gedämpft pausiert).</summary>
    private static IntPtr RenderGlyph(bool running)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var ringColor = running ? Color.FromArgb(0, 155, 184) : Color.FromArgb(104, 134, 151);
            var fillColor = running ? Color.FromArgb(0, 50, 67) : Color.FromArgb(104, 134, 151);

            using (var pen = new Pen(ringColor, 4f))
            {
                g.DrawEllipse(pen, 4, 4, 24, 24);
            }
            using (var hand = new Pen(fillColor, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(hand, 16, 14.5f, 16, 9f);
            }
            using var fill = new SolidBrush(fillColor);
            g.FillEllipse(fill, 13.5f, 13.5f, 5, 5);
        }

        return bmp.GetHicon();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        if (_iconRunning != IntPtr.Zero) NativeMethods.DestroyIcon(_iconRunning);
        if (_iconPaused != IntPtr.Zero) NativeMethods.DestroyIcon(_iconPaused);
    }
}
