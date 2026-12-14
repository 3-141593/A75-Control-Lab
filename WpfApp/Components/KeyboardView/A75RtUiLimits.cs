namespace WpfApp.Components.KeyboardView;

// UI only. Legacy hundredth-mm wire values and transport guards are unchanged.
internal static class A75RtUiLimits
{
    internal static double DownstrokeMax(double actuationMm) =>
        Math.Max(0, Math.Floor((2.0 - actuationMm) * 10 + 1e-8) / 10);
}
