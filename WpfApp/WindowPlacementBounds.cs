namespace WpfApp;

// Native WINDOWPLACEMENT uses workspace coordinates, not WPF desktop DIPs.
internal readonly record struct WindowPlacementBounds(int Left,int Top,int Width,int Height)
{
    internal static WindowPlacementBounds Fit(WindowPlacementBounds saved,WindowPlacementBounds work)
    {
        int width=Math.Clamp(saved.Width,Math.Min(320,work.Width),work.Width);
        int height=Math.Clamp(saved.Height,Math.Min(200,work.Height),work.Height);
        int left=(int)Math.Clamp((long)saved.Left,work.Left,(long)work.Left+work.Width-width);
        int top=(int)Math.Clamp((long)saved.Top,work.Top,(long)work.Top+work.Height-height);
        return new(left,top,width,height);
    }
}
