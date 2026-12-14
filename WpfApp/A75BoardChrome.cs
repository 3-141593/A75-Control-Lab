using System.Windows;
using System.Windows.Controls;
using Driver;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace WpfApp;

// Shared presentation only: never changes slot mapping or HID packets.
internal static class A75BoardChrome
{
    private static Brush B(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze(); return brush;
    }
    internal static readonly Brush Key = B(0x222d39), Line = B(0x3b4654), Board = B(0x101b26),
        Accent = B(0xb39ddb), Ink = B(0xf2f2f2), Muted = B(0xaeb6bf);
    internal static Canvas CreateCanvas() => new()
    {
        Width = A75VisualLayout.Width * A75VisualLayout.KeyUnit + 2 * A75VisualLayout.Inset,
        Height = 6 * A75VisualLayout.RowHeight + 2 * A75VisualLayout.Inset,
        Background = Board, ClipToBounds = true
    };
    internal static void Position(FrameworkElement cap, A75VisualKey k)
    {
        cap.Width = k.Width * A75VisualLayout.KeyUnit - A75VisualLayout.KeyGapX;
        cap.Height = A75VisualLayout.RowHeight - A75VisualLayout.KeyGapY;
        cap.Margin = new Thickness(0);
        Canvas.SetLeft(cap, A75VisualLayout.Inset + k.X * A75VisualLayout.KeyUnit);
        Canvas.SetTop(cap, A75VisualLayout.Inset + k.Row * A75VisualLayout.RowHeight);
    }
    internal static void AddKnob(Canvas canvas)
    {
        var knob = new Border { Width = 43, Height = 43, CornerRadius = new CornerRadius(24),
            BorderBrush = Line, BorderThickness = new Thickness(2), Background = Key,
            ToolTip = "Rotary knob — configuration protocol not verified for original A75" };
        Canvas.SetLeft(knob, 4 + 15.25 * A75VisualLayout.KeyUnit + 4);
        Canvas.SetTop(knob, 6); canvas.Children.Add(knob);
    }
}
