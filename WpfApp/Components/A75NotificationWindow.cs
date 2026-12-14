using System;
using System.Windows;
using System.Windows.Threading;
using WpfBorder = System.Windows.Controls.Border;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfBrush = System.Windows.Media.SolidColorBrush;
using WpfColor = System.Windows.Media.Color;

namespace WpfApp.Components;

// Foreground-independent, non-modal feedback. No keyboard focus or native alert sound.
internal sealed class A75NotificationWindow : Window
{
    private readonly DispatcherTimer timer;
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    private static WpfBrush Brush(byte r, byte g, byte b) => new(WpfColor.FromRgb(r,g,b));
    internal A75NotificationWindow(string heading, string detail, bool warning, int duration)
    {
        Width = 350; SizeToContent = System.Windows.SizeToContent.Height;
        WindowStyle = System.Windows.WindowStyle.None; ResizeMode = System.Windows.ResizeMode.NoResize;
        AllowsTransparency = true; Background = System.Windows.Media.Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false;
        IsHitTestVisible = false; WindowStartupLocation = WindowStartupLocation.Manual;
        var accent = warning ? Brush(244,188,110) : Brush(174,146,234);
        var body = new WpfStackPanel { Margin = new Thickness(15,12,16,13) };
        body.Children.Add(new WpfTextBlock { Text = "A75 CONTROL LAB", FontSize=10, FontWeight=FontWeights.SemiBold, Foreground=accent });
        body.Children.Add(new WpfTextBlock { Text = heading, FontSize=15, FontWeight=FontWeights.SemiBold,
            Foreground=Brush(245,244,250), TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,5,0,3) });
        body.Children.Add(new WpfTextBlock { Text = detail, FontSize=12, Foreground=Brush(188,190,204), TextWrapping=TextWrapping.Wrap });
        Content = new WpfBorder { Background=Brush(29,35,47), BorderBrush=accent, BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(12), Child=body };
        timer = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(Math.Clamp(duration,2000,10000)) };
        timer.Tick += (_, _) => Close();
        Closed += (_, _) => timer.Stop();
        var initial=SystemParameters.WorkArea; Left=initial.Right-Width-16; Top=Math.Max(initial.Top,initial.Bottom-108);
        SourceInitialized += (_, _) =>
        {
            // Native no-activation and click-through in addition to WPF focus flags.
            try
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                const int exStyle=-20, noActivate=0x08000000, transparent=0x20, toolWindow=0x80;
                SetWindowLong(hwnd,exStyle,GetWindowLong(hwnd,exStyle)|noActivate|transparent|toolWindow);
            }
            catch { /* The WPF window remains non-modal and ShowActivated=false. */ }
        };
        Loaded += (_, _) => { var work=SystemParameters.WorkArea; Left=work.Right-Width-16; Top=Math.Max(work.Top,work.Bottom-ActualHeight-16); timer.Start(); };
    }
}
