using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using Slider = System.Windows.Controls.Slider;
using Mouse = System.Windows.Input.Mouse;
using MouseButton = System.Windows.Input.MouseButton;
using MouseButtonState = System.Windows.Input.MouseButtonState;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using MouseButtonEventHandler = System.Windows.Input.MouseButtonEventHandler;
using MouseEventHandler = System.Windows.Input.MouseEventHandler;

namespace WpfApp;

// Own the entire left-button gesture, starting on either the track or thumb.
// A normal WPF move-to-point click jumps once but does not begin a thumb drag.
// Map absolute position over the track minus the thumb extent, independent
// of layout updates that can lag behind a fast mouse gesture.
internal static class SliderScrub
{
    internal static void Register()
    {
        EventManager.RegisterClassHandler(typeof(Slider), UIElement.PreviewMouseDownEvent,
            new MouseButtonEventHandler(Down), true);
        EventManager.RegisterClassHandler(typeof(Slider), UIElement.PreviewMouseMoveEvent,
            new MouseEventHandler(Move), true);
        EventManager.RegisterClassHandler(typeof(Slider), UIElement.PreviewMouseUpEvent,
            new MouseButtonEventHandler(Up), true);
        EventManager.RegisterClassHandler(typeof(Slider), FrameworkElement.UnloadedEvent,
            new RoutedEventHandler(Unloaded), true);
    }

    private static Track? GetTrack(Slider s) => s.Template?.FindName("PART_Track", s) as Track;

    private static void Update(Slider s, Track t, MouseEventArgs e)
    {
        var p = e.GetPosition(t);
        bool horizontal = t.Orientation == System.Windows.Controls.Orientation.Horizontal;
        double extent = horizontal ? t.ActualWidth : t.ActualHeight;
        double thumb = horizontal ? (t.Thumb?.ActualWidth ?? 0) : (t.Thumb?.ActualHeight ?? 0);
        double travel = extent - thumb;
        if (travel <= 0) return;
        double ratio = Math.Clamp(((horizontal ? p.X : p.Y) - thumb / 2) / travel, 0, 1);
        if (horizontal ? t.IsDirectionReversed : !t.IsDirectionReversed) ratio = 1 - ratio;
        double value = s.Minimum + ratio * (s.Maximum - s.Minimum);
        if (!double.IsFinite(value)) return;
        if (s.IsSnapToTickEnabled)
        {
            double best = s.Minimum;
            void Consider(double candidate)
            {
                if (candidate < s.Minimum || candidate > s.Maximum) return;
                if (Math.Abs(candidate - value) <= Math.Abs(best - value)) best = candidate;
            }
            Consider(s.Maximum);
            if (s.Ticks is { Count: > 0 } ticks)
                foreach (double tick in ticks) Consider(tick);
            else if (s.TickFrequency > 0)
            {
                double n = (value - s.Minimum) / s.TickFrequency;
                Consider(s.Minimum + Math.Floor(n) * s.TickFrequency);
                Consider(s.Minimum + Math.Ceiling(n) * s.TickFrequency);
            }
            value = best;
        }
        s.SetCurrentValue(RangeBase.ValueProperty, value);
    }

    private static void Down(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Slider s || !s.IsEnabled || e.ChangedButton != MouseButton.Left || GetTrack(s) is not Track t) return;
        s.Focus();
        if (!s.CaptureMouse()) return;
        Update(s, t, e);
        e.Handled = true;
    }
    private static void Move(object sender, MouseEventArgs e)
    {
        if (sender is not Slider s || Mouse.Captured != s) return;
        if (e.LeftButton != MouseButtonState.Pressed) { s.ReleaseMouseCapture(); return; }
        if (GetTrack(s) is Track t) Update(s, t, e);
        e.Handled = true;
    }
    private static void Up(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Slider s || Mouse.Captured != s || e.ChangedButton != MouseButton.Left) return;
        try { if (GetTrack(s) is Track t) Update(s, t, e); }
        finally { s.ReleaseMouseCapture(); }
        e.Handled = true;
    }
    private static void Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Slider s && Mouse.Captured == s) s.ReleaseMouseCapture();
    }
}
