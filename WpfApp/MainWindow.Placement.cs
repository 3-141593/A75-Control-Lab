using Driver;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;
namespace WpfApp;

public partial class MainWindow
{
    private sealed record SavedWindowPlacement(int Left,int Top,int Width,int Height,string Monitor,int MonitorLeft,int MonitorTop);
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeWindowPlacement
    {
        public int Length,Flags,ShowCommand;
        public POINT MinimumPosition,MaximumPosition;
        public RECT NormalPosition;
    }
    private readonly DispatcherTimer placementSaveTimer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private bool windowInitialized;

    private void InitializeWindowPlacement()
    {
        ShowInTaskbar=!ShouldStartMinimized;
        ShowActivated=!ShouldStartMinimized;
        placementSaveTimer.Tick+=(_,_)=>{placementSaveTimer.Stop();SaveWindowPlacement();};
        LocationChanged+=(_,_)=>QueuePlacementSave();
        SizeChanged+=(_,_)=>QueuePlacementSave();
    }
    private void QueuePlacementSave()
    {
        if(!_windowStateReady||_restoringWindowState||!IsVisible||WindowState==WindowState.Minimized)return;
        placementSaveTimer.Stop();placementSaveTimer.Start();
    }
    private void SaveWindowPlacement()
    {
        if(!_windowStateReady||_restoringWindowState)return;
        placementSaveTimer.Stop();
        try
        {
            IntPtr handle=new WindowInteropHelper(this).Handle;
            if(handle==IntPtr.Zero)return;
            var placement=new NativeWindowPlacement{Length=Marshal.SizeOf<NativeWindowPlacement>()};
            if(!GetWindowPlacement(handle,ref placement))return;
            var rect=placement.NormalPosition;
            if(rect.right<=rect.left||rect.bottom<=rect.top)return;
            var screen=Screen.FromHandle(handle);
            var saved=new SavedWindowPlacement(rect.left,rect.top,rect.right-rect.left,rect.bottom-rect.top,
                screen.DeviceName,screen.Bounds.Left,screen.Bounds.Top);
            settings.A75WindowPlacement=JsonSerializer.Serialize(saved);
            if(WindowState!=WindowState.Minimized)settings.A75WindowMaximized=WindowState==WindowState.Maximized;
            settings.Save();
        }
        catch(Exception ex){DebugLogger.Log("Window placement save: "+ex.Message);}
    }
    private void RestoreWindowPlacement()
    {
        _restoringWindowState=true;
        try
        {
            IntPtr handle=new WindowInteropHelper(this).Handle;
            // A failed dark-title request on older Windows leaves the normal
            // system caption usable. No custom caption sizing is installed.
            int dark=1;
            if(DwmSetWindowAttribute(handle,20,ref dark,sizeof(int))!=0)
                _=DwmSetWindowAttribute(handle,19,ref dark,sizeof(int));
            if(!string.IsNullOrWhiteSpace(settings.A75WindowPlacement))
            {
                var saved=JsonSerializer.Deserialize<SavedWindowPlacement>(settings.A75WindowPlacement);
                if(saved is not null&&saved.Width>0&&saved.Height>0)
                {
                    var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==saved.Monitor)
                        ?? Screen.FromRectangle(new System.Drawing.Rectangle(saved.Left,saved.Top,saved.Width,saved.Height));
                    // rcNormalPosition is relative to the workspace. Its origin
                    // on this monitor is the monitor origin, even for top/left taskbars.
                    var work=new WindowPlacementBounds(screen.Bounds.Left,screen.Bounds.Top,screen.WorkingArea.Width,screen.WorkingArea.Height);
                    var desired=new WindowPlacementBounds(
                        (int)Math.Clamp((long)saved.Left-saved.MonitorLeft+screen.Bounds.Left,int.MinValue,int.MaxValue),
                        (int)Math.Clamp((long)saved.Top-saved.MonitorTop+screen.Bounds.Top,int.MinValue,int.MaxValue),saved.Width,saved.Height);
                    var fitted=WindowPlacementBounds.Fit(desired,work);
                    var placement=new NativeWindowPlacement
                    {
                        Length=Marshal.SizeOf<NativeWindowPlacement>(),ShowCommand=0,
                        MinimumPosition=new POINT{x=-1,y=-1},MaximumPosition=new POINT{x=-1,y=-1},
                        NormalPosition=new RECT{left=fitted.Left,top=fitted.Top,right=fitted.Left+fitted.Width,bottom=fitted.Top+fitted.Height}
                    };
                    if(!SetWindowPlacement(handle,ref placement))DebugLogger.Log("Windows could not restore saved window placement.");
                }
            }
            // During tray startup do not show or minimize a real window at all.
            if(!ShouldStartMinimized)WindowState=settings.A75WindowMaximized?WindowState.Maximized:WindowState.Normal;
        }
        catch(Exception ex){DebugLogger.Log("Window placement restore: "+ex.Message);}
        finally{_restoringWindowState=false;}
    }
    internal void StartInTray()
    {
        ShowInTaskbar=false;ShowActivated=false;
        // Create the message-only presence of the hidden main HWND so second
        // launches can restore it, and initialize the existing app workflow once.
        // Calling Show/Minimize here creates a phantom taskbar/minimized window.
        new WindowInteropHelper(this).EnsureHandle();
        Window_Loaded(this,new RoutedEventArgs());
    }
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool GetWindowPlacement(IntPtr handle,ref NativeWindowPlacement placement);
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool SetWindowPlacement(IntPtr handle,ref NativeWindowPlacement placement);
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
}
