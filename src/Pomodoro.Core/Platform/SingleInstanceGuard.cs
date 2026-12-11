using System.Runtime.Versioning;
using System.Threading;

namespace Pomodoro.Core.Platform;

/// <summary>
/// Single-Instance-Wächter über benannten Mutex + benanntes AutoReset-Event (Beiderraum des
/// Benutzers, keine Admin-Rechte). Windows-spezifisch: Die benannten Kernel-Objekte leben im
/// Local-\Beiderraum des aktuellen Benutzers.
///
/// Zweiter Start: signalisiert die laufende Instanz über das Event, diese hebt ihr Fenster
/// hervor; der zweite Prozess beendet sich.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SingleInstanceGuard : IDisposable
{
    public const string MutexName = @"Local\PomodoroTimer.SingleInstance.v1";
    public const string ShowSignalName = @"Local\PomodoroTimer.ShowSignal.v1";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showSignal;
    private readonly Thread _listenerThread;
    private bool _disposed;

    /// <summary>Die laufende Instanz soll ihr Fenster anzeigen/hervorheben.</summary>
    public event EventHandler? ShowRequested;

    private SingleInstanceGuard(Mutex mutex, EventWaitHandle showSignal)
    {
        _mutex = mutex;
        _showSignal = showSignal;
        _listenerThread = new Thread(ListenerLoop)
        {
            IsBackground = true,
            Name = "PomodoroSingleInstanceListener",
        };
        _listenerThread.Start();
    }

    /// <summary>
    /// Versucht, die Single-Instance-Sperre zu übernehmen.
    /// </summary>
    /// <param name="guard">Bei Erfolg: die zu haltende Instanz (via using/Dispose freigeben).</param>
    /// <returns>false, wenn bereits eine Instanz läuft (deren Fenster wird gehoben).</returns>
    public static bool TryAcquire(out SingleInstanceGuard? guard) =>
        TryAcquire(MutexName, ShowSignalName, out guard);

    /// <summary>
    /// Wie <see cref="TryAcquire(out SingleInstanceGuard?)"/>, aber mit eigenen
    /// Kernel-Objektnamen (ermöglicht isolierte Tests ohne Kollision mit der App).
    /// </summary>
    public static bool TryAcquire(string mutexName, string showSignalName, out SingleInstanceGuard? guard)
    {
        guard = null;

        bool createdNew;
        var mutex = new Mutex(true, mutexName, out createdNew);
        if (!createdNew)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(showSignalName);
                existing.Set();
            }
            catch (Exception)
            {
                // Laufende Instanz ist bereits dabei, sich zu beenden – dann gibt es kein Event.
            }
            mutex.Dispose();
            return false;
        }

        try
        {
            var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, showSignalName);
            guard = new SingleInstanceGuard(mutex, showSignal);
            return true;
        }
        catch
        {
            mutex.Dispose();
            return false;
        }
    }

    private void ListenerLoop()
    {
        try
        {
            while (true)
            {
                bool signaled;
                try
                {
                    signaled = _showSignal.WaitOne(1000);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    break;
                }

                if (!signaled) continue;

                var handler = ShowRequested;
                if (handler is not null)
                {
                    try
                    {
                        handler(this, EventArgs.Empty);
                    }
                    catch
                    {
                        // Handler-Fehler dürfen den Listener nicht beenden.
                    }
                }
            }
        }
        catch
        {
            // Hintergrund-Listener: niemals unbehandelte Exception im Thread.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _showSignal.Dispose(); // lässt den Listener-Loop aussteigen
            _listenerThread.Join(1500);
        }
        catch
        {
            // Abschaltung darf nie fehlschlagen
        }
        _mutex.Dispose();
    }
}
