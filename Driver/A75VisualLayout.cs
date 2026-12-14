namespace Driver;

// Physical cap geometry for the captured original A75 ANSI. The remap and
// LED address spaces are intentionally separate: End is remap 100 / LED 99.
// The End LED label is inferred from the one differing captured slot.
public sealed record A75VisualKey(string Code, string Label, int RemapSlot, int LedSlot,
    double X, int Row, double Width);

public static class A75VisualLayout
{
    public const double Width = 16.25;
    public const double KeyUnit = 56, RowHeight = 51, Inset = 4, KeyGapX = 4, KeyGapY = 5;
    // Coordinates are in the unscaled keyboard canvas. Inclusive intersection
    // also allows a horizontal or vertical drag through the centres of caps.
    public static int[] LedSlotsInRectangle(double x1,double y1,double x2,double y2)
    {
        double left=Math.Min(x1,x2), right=Math.Max(x1,x2), top=Math.Min(y1,y2), bottom=Math.Max(y1,y2);
        return Keys.Where(k=>{
            double x=Inset+k.X*KeyUnit,y=Inset+k.Row*RowHeight;
            return left<=x+k.Width*KeyUnit-KeyGapX && right>=x && top<=y+RowHeight-KeyGapY && bottom>=y;
        }).Select(k=>k.LedSlot).ToArray();
    }
    public static IReadOnlyList<A75VisualKey> Keys { get; } = Build();
    private static IReadOnlyList<A75VisualKey> Build()
    {
        var result = new List<A75VisualKey>();
        for (int row = 0; row < KeyboardLayout.A75Pro.Count; row++)
        {
            double x = 0;
            foreach (var k in KeyboardLayout.A75Pro[row])
            {
                // Physical ANSI 75% rows with the separated navigation column.
                if (k.Column == "nav") x = 15.25;
                if (k.Code == "up") x = 14.25;
                if (k.Code == "left") x = 13.25;
                if (row == 0 && k.Code is ("f1" or "f5" or "f9")) x += .25;
                if (row == 0 && k.Code == "del") x = 14.25;
                var label = k.Code switch { "fn2" => "Fn2", "space" => "Space", "grave" => "` ~", _ => k.Label };
                result.Add(new(k.Code,label,k.KeyIndex,k.Code=="end"?99:k.KeyIndex,x,row,k.Width));
                x += k.Width;
            }
        }
        return result.AsReadOnly();
    }
}
