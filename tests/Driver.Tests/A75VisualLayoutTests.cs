using Driver;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75VisualLayoutTests
{
    [Fact] public void AllCapturedLedsAppearExactlyOnce()
    {
        var keys=A75VisualLayout.Keys;
        Assert.Equal(82,keys.Count);
        Assert.Equal(82,keys.Select(k=>k.RemapSlot).Distinct().Count());
        Assert.Equal(A75LightingProtocol.Slots().Order().ToArray(),keys.Select(k=>k.LedSlot).Order().ToArray());
        foreach(var row in keys.GroupBy(k=>k.Row))
        {
            double right=0;
            foreach(var key in row.OrderBy(k=>k.X))
            {
                Assert.True(key.X>=right,$"Overlapping key {key.Code}");
                right=key.X+key.Width;Assert.True(right<=A75VisualLayout.Width);
            }
        }
    }
    [Fact] public void VisualKeysUseCorrectWireSlots()
    {
        var keys=A75VisualLayout.Keys.ToDictionary(k=>k.Code);
        Assert.Equal(43,keys["q"].RemapSlot);Assert.Equal(44,keys["w"].LedSlot);
        Assert.Equal(64,keys["a"].RemapSlot);Assert.Equal(92,keys["m"].RemapSlot);
        Assert.Equal(100,keys["end"].RemapSlot);Assert.Equal(99,keys["end"].LedSlot);
        var draft=new A75Draft{Mode=19};draft.Remaps[2*128+keys["q"].RemapSlot]=0x59;draft.Remaps[3*128+keys["a"].RemapSlot]=0x59;
        Assert.Equal("2BFC00590000",Convert.ToHexString(draft.BuildRemap().Entry(2,43)));
        Assert.Equal("40FC00590000",Convert.ToHexString(draft.BuildRemap().Entry(3,64)));
        draft.Colors[keys["q"].LedSlot]=0xff0000;draft.Colors[keys["w"].LedSlot]=0x00ff00;
        var p=draft.BuildLighting()[2];Assert.Equal(new byte[]{0xab,255,0,0,0xac,0,255,0},p.AsSpan(24,8).ToArray());
        Assert.False(A75Safety.LiveEnabled);
    }
    [Fact] public void MarqueeUsesPhysicalCapBoundsAndLedSlots()
    {
        var keys=A75VisualLayout.Keys.ToDictionary(k=>k.Code);
        (double X,double Y) Center(A75VisualKey k)=>(A75VisualLayout.Inset+(k.X+k.Width/2)*A75VisualLayout.KeyUnit-2,A75VisualLayout.Inset+k.Row*A75VisualLayout.RowHeight+23);
        var q=Center(keys["q"]);var w=Center(keys["w"]);var e=Center(keys["e"]);
        Assert.Equal(new[]{43},A75VisualLayout.LedSlotsInRectangle(q.X,q.Y,q.X,q.Y));
        Assert.Equal(new[]{43,44,45},A75VisualLayout.LedSlotsInRectangle(q.X,q.Y,e.X,e.Y));
        Assert.Equal(new[]{43,44,45},A75VisualLayout.LedSlotsInRectangle(e.X,e.Y,q.X,q.Y));
        Assert.Equal(new[]{43,44},A75VisualLayout.LedSlotsInRectangle(q.X,q.Y,w.X,w.Y));
        var end=Center(keys["end"]);Assert.Equal(new[]{99},A75VisualLayout.LedSlotsInRectangle(end.X,end.Y,end.X,end.Y));
        Assert.Empty(A75VisualLayout.LedSlotsInRectangle(-10,-10,-1,-1));
        Assert.Equal(82,A75VisualLayout.LedSlotsInRectangle(-10,-10,2000,2000).Length);
        // A point in the four-pixel gap between Q and W hits neither.
        double gap=A75VisualLayout.Inset+(keys["q"].X+keys["q"].Width)*A75VisualLayout.KeyUnit-2;
        Assert.Empty(A75VisualLayout.LedSlotsInRectangle(gap,q.Y,gap,q.Y));
    }
}
