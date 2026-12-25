using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace WpfApp;

public partial class Program
{
    public static readonly string APP_DIR = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "A75 Control Lab");

    private const string MutexName = "Global\\A75ControlLab_SingleInstance";

    /// <summary>
    /// The process-wide single-instance lock, exposed so the install
    /// redirect can drop it before launching the canonical exe (see
    /// <see cref="ReleaseSingleInstanceLock"/>).
    /// </summary>
    private static Mutex? _singleInstanceMutex;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllocConsole();

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Any(a => a is not ("--a75-protocol-preview" or "--a75-detect" or "--a75-rgb-test" or "--start-minimized" or "--verbose-log" or "--a75-offline")))
        {
            System.Windows.MessageBox.Show("Unsupported launch option. Use A75 Control Lab or Run-Offline.cmd.");
            return;
        }
        if (args.Contains("--a75-protocol-preview"))
        {
            SliderScrub.Register();
            var previewApp = new System.Windows.Application();
            previewApp.Run(new System.Windows.Window { Title=$"A75 Control Lab v{UpdateChecker.CurrentLabel} — Offline editor", Width=1120, Height=860, MinWidth=680, MinHeight=530, Content=new A75ProtocolPreview() });
            return;
        }
        // Wait before claiming the singleton or initializing WPF. A manual
        // launch during the delay can start immediately and wins the mutex.
        bool loginLaunch = args.Contains("--start-minimized");
        if (loginLaunch && !StartupGate.AllowLoginLaunch(MutexName)) return;
        using var mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // A pinned/desktop shortcut may start another process while the
            // existing window is hidden. Wake it without taking over HID.
            // A duplicate startup registration must not open the window.
            if (!args.Contains("--start-minimized")) SignalExistingInstanceToShow();
            return;
        }
        // Hardware mode by default; no startup configuration writes. Explicit offline/detect modes remain.
        Driver.A75RgbTrial.Enabled = !args.Contains("--a75-offline") && !args.Contains("--a75-detect");
        Driver.A75Safety.DetectEnabled = args.Contains("--a75-detect");
        MainWindow.ShouldStartMinimized = loginLaunch;
        try
        {
            SliderScrub.Register();
            App app = new();
            app.InitializeComponent();
            app.Run();
        }
        catch (Exception ex) when (loginLaunch)
        {
            // Do not open a blocking error dialog during unattended login.
            Driver.DebugLogger.Log($"Login startup failed: {ex}");
        }
        finally { App.Application_Exit(); }
    }

    /// <summary>
    /// Drops the single-instance lock so a redirect target (the canonical
    /// install launched by <see cref="InstallationManager"/>) can acquire
    /// it with createdNew=true and start normally.
    ///
    /// Without this, the just-launched canonical races this still-shutting-
    /// down process for the named mutex, loses (createdNew=false), and then
    /// fails to take over because the takeover path matches the old process
    /// by exact filename — which breaks when the running copy is a browser
    /// duplicate like "DrunkDeer-Control (5).exe". Net effect: the dialog
    /// vanishes and nothing opens. Releasing here removes the race entirely.
    ///
    /// Called on the WPF dispatcher thread, which is the same STA thread
    /// that acquired the mutex in Main — so ReleaseMutex() is valid.
    /// </summary>
    internal static void ReleaseSingleInstanceLock()
    {
        var m = _singleInstanceMutex;
        if (m is null) return;
        _singleInstanceMutex = null;
        try { m.ReleaseMutex(); } catch { /* not owned — fine, just close it */ }
        try { m.Dispose(); } catch { }
    }

    /// <summary>
    /// Matches our process under any name a copy may run as: "DrunkDeer
    /// Control", "DrunkDeer-Control", "DrunkDeerControl", optionally with a
    /// browser-duplicate " (N)" suffix. Discovery must NOT depend on an exact
    /// filename — otherwise a second launch of a differently-named copy
    /// fails to find the running instance and silently does nothing.
    /// </summary>
    private static readonly Regex OurProcessNamePattern =
        new(@"^drunkdeer[ -]?control( \(\d+\))?$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Process-independent "please show yourself" signal. RegisterWindowMessage
    /// returns the same id in every process for the same string, so a second
    /// launch and the running instance agree on it with zero shared state.
    /// Broadcast via HWND_BROADCAST, it reaches the running instance even
    /// when its window is hidden in the tray — no PID / filename / window-title
    /// matching required.
    /// </summary>
    internal static readonly int ShowExistingMessage =
        unchecked((int)RegisterWindowMessageW("A75ControlLab_ShowExisting_v1"));

    /// <summary>
    /// Process-independent "please dispose HID and exit" signal. Used by the
    /// update-takeover path to let the running instance release its USB
    /// handles cleanly before we exit, rather than killing it mid-flight.
    ///
    /// Why this matters: <see cref="Process.Kill"/> on the old process leaves
    /// the OS USB stack in a half-released state for the keyboard's composite
    /// device. The next instance's HidSharp enumeration then can't see the
    /// keyboard at all (not even its kbd interface — verified on a gen-1 A75
    /// Pro mid-typing 2026-05-26) until the user physically replugs. The
    /// graceful path disposes:
    ///   - KeyboardManager → closes the gen-1 HidStream + clears any gen-2
    ///     vendor channels (HidDeviceExtensions.ClearAllGen2Channels)
    ///   - IGen2WebHidTransport → tears down the WebView2 host so the WebHID
    ///     picker releases its claims on VID 0x19F5 devices
    /// Both must happen before the process exits; the broadcast handler in
    /// MainWindow.WindowProcHook does that ordering.
    /// </summary>
    internal static readonly int ShutdownExistingMessage =
        unchecked((int)RegisterWindowMessageW("A75ControlLab_ShutdownRequest_v1"));

    private static readonly nint HWND_BROADCAST = 0xFFFF;

    // True when AutoUpdater has just swapped this exe in: the previous
    // version is left beside us as "<exe>.bak" until our first launch
    // deletes it (AutoUpdater.CleanupBakIfPresent).
    private static bool JustSwappedInByUpdater()
    {
        var path = Environment.ProcessPath;
        return path is not null && File.Exists(path + ".bak");
    }

    private static void BringExistingInstanceToFront()
    {
        var currentPath = Environment.ProcessPath;
        var selfPid = System.Diagnostics.Process.GetCurrentProcess().Id;
        var existing = FindOtherInstance(selfPid);

        if (existing is not null && currentPath is not null)
        {
            string? runningPath = null;
            try { runningPath = existing.MainModule?.FileName; } catch { }

            if (runningPath is not null &&
                !string.Equals(currentPath, runningPath, StringComparison.OrdinalIgnoreCase))
            {
                // Different exe → update scenario. Broadcast a graceful shutdown
                // request so the running instance disposes its HID resources
                // (gen-1 HidStream + gen-2 WebView2 channels) before exiting.
                // Kill() leaves the keyboard's USB composite device in a state
                // where HidSharp can't enumerate it again until a physical
                // replug — verified mid-typing on a gen-1 A75 Pro 2026-05-26.
                //
                // CloseMainWindow alone is not enough: MainWindow.OnClosing
                // intercepts WM_CLOSE to hide-to-tray. The broadcast handler
                // sets _forceClose=true AND disposes HID first.
                //
                // Older builds (pre this commit) don't subscribe to the
                // shutdown message; WaitForExit will time out and we'll fall
                // through to Kill — same behaviour as before for those.
                RequestExistingInstanceToShutdown();
                if (!existing.WaitForExit(5000))
                {
                    try { existing.CloseMainWindow(); } catch { }
                    if (!existing.WaitForExit(1500))
                        try { existing.Kill(); } catch { }
                }
                _shouldContinueAfterKillingOld = true;
                return;
            }
        }

        // Same exe, or we couldn't introspect the running one: just ask it
        // to surface its window. This works even when it's hidden in the
        // tray and regardless of how either copy's file is named.
        SignalExistingInstanceToShow();
    }

    /// <summary>
    /// Finds another running copy of this app by normalized process name —
    /// independent of the exact ".exe" filename, so browser duplicates like
    /// "DrunkDeer-Control (5)" still resolve to the running instance.
    /// </summary>
    private static System.Diagnostics.Process? FindOtherInstance(int selfPid)
    {
        try
        {
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (p.Id == selfPid) continue;
                    if (OurProcessNamePattern.IsMatch(p.ProcessName))
                        return p;
                }
                catch { /* process exited / access denied — skip */ }
            }
        }
        catch { /* GetProcesses failed — treat as none found */ }
        return null;
    }

    private static void SignalExistingInstanceToShow()
    {
        if (ShowExistingMessage == 0) return; // registration failed — nothing we can do
        PostMessageW(HWND_BROADCAST, (uint)ShowExistingMessage, nint.Zero, nint.Zero);
    }

    private static void RequestExistingInstanceToShutdown()
    {
        if (ShutdownExistingMessage == 0) return;
        PostMessageW(HWND_BROADCAST, (uint)ShutdownExistingMessage, nint.Zero, nint.Zero);
    }

    internal static bool _shouldContinueAfterKillingOld = false;

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial uint RegisterWindowMessageW(string lpString);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint hWnd, uint Msg, nint wParam, nint lParam);
}
