using System.Runtime.InteropServices;

namespace Yad.Core;

/// <summary>
/// Allows one Yed per Windows session. Two copies would create two virtual pads, so a
/// second launch only asks the running one to show its window.
/// </summary>
public static class SingleInstance
{
    private const string MutexName = @"Local\Yed.SingleInstance";
    private const string ShowEventName = @"Local\Yed.ShowWindow";
    private static Mutex? _mutex;
    private static EventWaitHandle? _show;

    /// <summary>True for the first copy. False when another copy already runs.</summary>
    public static bool TryClaim()
    {
        // The event exists before the mutex is claimed, so a signal sent during startup isn't lost.
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _mutex = new Mutex(false, MutexName);
        try { return _mutex.WaitOne(0); }
        catch (AbandonedMutexException) { return true; } // the last copy crashed
    }

    /// <summary>Second copy: asks the running one to come to the front.</summary>
    public static void SignalRunning()
    {
        AllowSetForegroundWindow(-1); // this process was just launched by the user, so it may pass focus on
        _show?.Set();
    }

    /// <summary>First copy: runs <paramref name="show"/> (on a pool thread) whenever another copy is launched.</summary>
    public static void OnShowRequested(Action show)
    {
        if (_show != null)
            ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
}
