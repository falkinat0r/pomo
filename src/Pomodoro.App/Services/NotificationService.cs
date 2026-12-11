using System.Security;
using System.Windows;
using System.Windows.Interop;

namespace Pomodoro.App.Services;

/// <summary>
/// Benachrichtigungen bei Phasenende.
/// Kette: WinRT-Toast (Win10 2004+/Win11) → Tray-Balloon → Taskbar-Flash.
/// Die In-App-Banner-Anzeige liegt beim MainViewModel (immer sichtbar, wenn das Fenster offen ist).
/// </summary>
public sealed class NotificationService
{
    public const string AppId = "PomodoroTimer.Local";

    private readonly System.Windows.Forms.NotifyIcon? _balloonIcon;

    public NotificationService(System.Windows.Forms.NotifyIcon? balloonIcon)
    {
        _balloonIcon = balloonIcon;
        NativeMethods.SetAppUserModelID(AppId);
    }

    /// <summary>
    /// Zeigt die Phasen-Benachrichtigung über die verfügbaren Kanäle.
    /// Gibt true zurück, wenn ein Systemkanal (Toast/Balloon) zugestellt wurde.
    /// </summary>
    public bool ShowPhaseNotification(string title, string body, IntPtr mainWindowHandle)
    {
        if (TryShowToast(title, body))
            return true;

        if (TryShowBalloon(title, body))
            return true;

        // Fallback: Taskbar-Blitz (nur, wenn Fenster sichtbar wäre; harmlos sonst)
        NativeMethods.FlashWindow(mainWindowHandle);
        return false;
    }

    private bool TryShowToast(string title, string body)
    {
        try
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                return false;

            WinRT.ComWrappersSupport.InitializeComWrappers();

            var xml = new Windows.Data.Xml.Dom.XmlDocument();
            xml.LoadXml(
                $@"<toast><visual><binding template='ToastText02'>" +
                $@"<text id='1'>{SecurityElement.Escape(title)}</text>" +
                $@"<text id='2'>{SecurityElement.Escape(body)}</text>" +
                $@"</binding></visual></toast>");

            var toast = new Windows.UI.Notifications.ToastNotification(xml);
            var notifier = Windows.UI.Notifications.ToastNotificationManager
                .GetDefault()
                .CreateToastNotifier(AppId);
            notifier.Show(toast);
            return true;
        }
        catch
        {
            // Toast nicht verfügbar (z. B. Benachrichtigungsbereich deaktiviert) → Fallback
            return false;
        }
    }

    private bool TryShowBalloon(string title, string body)
    {
        try
        {
            if (_balloonIcon is { Visible: true })
            {
                _balloonIcon.ShowBalloonTip(5000, title, body, System.Windows.Forms.ToolTipIcon.Info);
                return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }
}
