// Credit to: https://github.com/juv/vibranceGUI/blob/master/vibrance.GUI/common/WinEventHook.cs

using System.Diagnostics;
using System.Runtime.InteropServices;
using Driver;

namespace WpfApp.Hooks;

public class WinEventHookEventArgs : EventArgs
{
    public uint ProcessId { get; set; }
    public required Process Process { get; set; }
    public IntPtr Handle { get; set; }
}

public sealed partial class WinEventHook
{

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr
       hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess,
       uint idThread, uint dwFlags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(IntPtr hWinEventHook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    internal static bool IsCurrentForeground(IntPtr window) =>
        window != IntPtr.Zero && GetForegroundWindow() == window;

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    private struct WinEvent
    {
        public const uint WineventOutofcontext = 0x0000; // Events are ASYNC

        public const uint EventSystemForeground = 0x0003;
    }

    public event EventHandler<WinEventHookEventArgs>? WinEventHookHandler;
    private readonly WinEventDelegate procDelegate;

    public WinEventHook() => procDelegate = WinEventProc;

    private IntPtr _winEventHookHandle;

    public void Start()
    {
        if (_winEventHookHandle != IntPtr.Zero) return;
        _winEventHookHandle = SetWinEventHook(WinEvent.EventSystemForeground,
            WinEvent.EventSystemForeground, IntPtr.Zero, procDelegate, 0, 0,
            WinEvent.WineventOutofcontext | 0x0002); // WINEVENT_SKIPOWNPROCESS
        if (_winEventHookHandle == IntPtr.Zero)
            DebugLogger.Log("Foreground hook registration failed.");
    }

    public void RemoveWinEventHook()
    {
        if (_winEventHookHandle == IntPtr.Zero) return;
        if (!UnhookWinEvent(_winEventHookHandle))
            DebugLogger.Log("Foreground hook removal failed.");
        _winEventHookHandle = IntPtr.Zero;
    }

    private void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        try
        {
            // Focus can change again before an asynchronous event arrives.
            if (!IsCurrentForeground(hwnd)) return;
            GetWindowThreadProcessId(hwnd, out uint processId);
            if (processId == 0 || processId == (uint)Environment.ProcessId) return;
            using var p = Process.GetProcessById((int)processId);
            // No synchronous window-title queries against other processes.
            DispatchWinEventHookEvent(new WinEventHookEventArgs
            {
                Handle = hwnd, Process = p, ProcessId = processId
            });
        }
        catch (InvalidOperationException) { } // process exited
        catch (ArgumentException) { } // process exited
        catch (Exception ex)
        {
            // Exceptions must never escape a native WinEvent callback.
            DebugLogger.Log($"Foreground hook: {ex.Message}");
        }
    }

    private void DispatchWinEventHookEvent(WinEventHookEventArgs e)
    {
        WinEventHookHandler?.Invoke(this, e);
    }
}
