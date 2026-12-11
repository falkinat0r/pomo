using System.Runtime.InteropServices;

namespace Pomodoro.App.Services;

/// <summary>Win32-P/Invoke-Endpunkte (alle optional, nie kritisch).</summary>
internal static class NativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    private const uint FLASHW_STOP = 0;
    private const uint FLASHW_CAPTION = 1;
    private const uint FLASHW_TRAY = 2;
    private const uint FLASHW_ALL = FLASHW_CAPTION | FLASHW_TRAY;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool FlashWindowEx(ref FLASHWINFO flashInfo);

    /// <summary>Taskleisten-/Fenster-Blitz – In-App-Fallback-Signal.</summary>
    public static void FlashWindow(IntPtr hwnd, int count = 3)
    {
        if (hwnd == IntPtr.Zero) return;
        var info = new FLASHWINFO
        {
            cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
            hwnd = hwnd,
            dwFlags = FLASHW_ALL,
            uCount = (uint)count,
            dwTimeout = 0,
        };
        try { FlashWindowEx(ref info); } catch { /* nie kritisch */ }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appID);

    /// <summary>AppUserModelID für WinRT-Toasts (unpackaged Desktop-App).</summary>
    public static void SetAppUserModelID(string appID)
    {
        try { SetCurrentProcessExplicitAppUserModelID(appID); } catch { /* nie kritisch */ }
    }

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    /// <summary>Setzt das Fenster in den Vordergrund (best effort; Windows-Foreground-Lock beachten).</summary>
    public static bool SetForeground(IntPtr hWnd)
    {
        try { return SetForegroundWindow(hWnd); } catch { return false; }
    }

    /// <summary>Ist <paramref name="hWnd"/> gerade das Vordergrund-Fenster?</summary>
    public static bool IsForeground(IntPtr hWnd) => GetForegroundWindow() == hWnd;
}
