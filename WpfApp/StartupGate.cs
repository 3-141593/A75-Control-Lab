using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Driver;

namespace WpfApp;

// The login launch runs in its own process. Keep WPF, tray registration,
// device discovery and hooks out of Explorer's initial startup period.
internal static class StartupGate
{
    internal enum Result { Ready, AnotherInstance, ShellUnavailable }
    internal static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);
    internal static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan StablePeriod = TimeSpan.FromSeconds(3);

    // Separate the wait policy from native calls so slow/restarting-shell
    // scenarios can be tested without Windows or real-time delays.
    internal static Result Wait(Func<bool> shellReady, Func<bool> anotherInstance,
        Func<TimeSpan> elapsed, Action<TimeSpan> pause)
    {
        TimeSpan? readySince = null;
        while (elapsed() < Timeout)
        {
            if (anotherInstance()) return Result.AnotherInstance;
            if (elapsed() >= InitialDelay)
            {
                if (shellReady())
                {
                    var now = elapsed();
                    readySince ??= now;
                    if (now < Timeout && now - readySince.Value >= StablePeriod)
                        return Result.Ready;
                }
                else readySince = null;
            }
            pause(TimeSpan.FromSeconds(1));
        }
        return Result.ShellUnavailable;
    }

    internal static bool AllowLoginLaunch(string mutexName)
    {
        try
        {
            DebugLogger.Log("Login startup: waiting for Windows shell readiness before initializing the app.");
            var clock = Stopwatch.StartNew();
            var result = Wait(ShellReady, () =>
            {
                if (!Mutex.TryOpenExisting(mutexName, out var existing)) return false;
                existing.Dispose();
                return true;
            }, () => clock.Elapsed, Thread.Sleep);
            DebugLogger.Log($"Login startup: {result} after {clock.Elapsed.TotalSeconds:F1}s.");
            return result == Result.Ready;
        }
        catch (Exception ex)
        {
            DebugLogger.Log($"Login startup: readiness check failed; open the app manually. {ex}");
            return false;
        }
    }

    private static bool ShellReady()
    {
        var shell = GetShellWindow();
        var taskbar = FindWindowW("Shell_TrayWnd", null);
        return shell != IntPtr.Zero && taskbar != IntPtr.Zero &&
               Responds(shell) && Responds(taskbar);
    }

    // WM_NULL has no side effects. Never block indefinitely on a busy or
    // crashed Explorer. No attempts to restart or otherwise modify it.
    private static bool Responds(IntPtr window) =>
        SendMessageTimeoutW(window, 0, IntPtr.Zero, IntPtr.Zero,
            0x0002 | 0x0020, 250, out _) != IntPtr.Zero; // ABORTIFHUNG | ERRORONEXIT

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr FindWindowW(string className, string? windowName);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SendMessageTimeoutW(IntPtr hwnd, uint message,
        IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out UIntPtr result);
}
