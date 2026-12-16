using Driver;
using Xunit;
namespace DrunkDeer.Tests;

public sealed class A75LightingPreviewTests
{
    private static int Dim(int rgb)=>((int)Math.Round(((rgb>>16)&255)*.88)<<16)
        |((int)Math.Round(((rgb>>8)&255)*.88)<<8)|(int)Math.Round((rgb&255)*.88);
    [Fact] public void OffAndCustomUseSavedColoursWithoutAnimation()
    {
        var key=A75VisualLayout.Keys[0];
        var draft=new A75Draft{Mode=0};draft.Colors[key.LedSlot]=0x123456;
        Assert.Equal(0,A75LightingPreview.Sample(draft,key,1));
        draft.Mode=19;
        Assert.Equal(0x102e4c,A75LightingPreview.Sample(draft,key,0));
        Assert.Equal(0x102e4c,A75LightingPreview.Sample(draft,key,2));
        Assert.Equal(0,A75LightingPreview.Sample(draft,A75VisualLayout.Keys[1],2));
    }
    [Fact] public void StaticPaletteIsUniformAndBrightnessScalesIt()
    {
        var draft=new A75Draft{Mode=2,Brightness=9};
        for(int i=1;i<=7;i++)
        {
            draft.Palette=i;
            Assert.All(A75VisualLayout.Keys,k=>Assert.Equal(Dim(A75LightingPreview.PaletteRgb(i)),A75LightingPreview.Sample(draft,k,1)));
            Assert.Equal(i,draft.BuildLighting()[0][7]);
        }
        draft.Palette=1;draft.Brightness=3;
        Assert.Equal(0x4b0000,A75LightingPreview.Sample(draft,A75VisualLayout.Keys[0],0));
    }
    [Fact] public void SpectrumCyclesUniformlyAndWaveSpectrumVariesAcrossKeys()
    {
        var draft=new A75Draft{Mode=3,Brightness=9};var keys=A75VisualLayout.Keys;
        Assert.Single(keys.Select(k=>A75LightingPreview.Sample(draft,k,.1)).Distinct());
        Assert.NotEqual(A75LightingPreview.Sample(draft,keys[0],.1),A75LightingPreview.Sample(draft,keys[0],.5));
        draft.Mode=7;
        Assert.True(keys.Select(k=>A75LightingPreview.Sample(draft,k,.1)).Distinct().Count()>1);
        Assert.True(A75LightingPreview.CyclesPerSecond(7,9)>A75LightingPreview.CyclesPerSecond(7,0));
    }
    [Fact] public void EachEffectHasItsOwnMonotonicSpeedRange()
    {
        for(int mode=0;mode<20;mode++)
        {
            if(!A75LightingPreview.IsAnimated(mode))
            {
                Assert.Equal(0.0,A75LightingPreview.CyclesPerSecond(mode,9));
                continue;
            }
            for(int speed=0;speed<10;speed++)
            {
                double rate=A75LightingPreview.CyclesPerSecond(mode,speed);
                Assert.InRange(rate,.001,3.0);
                if(speed>0)Assert.True(rate>A75LightingPreview.CyclesPerSecond(mode,speed-1));
            }
        }
        Assert.NotEqual(A75LightingPreview.CyclesPerSecond(3,9),A75LightingPreview.CyclesPerSecond(7,9));
        Assert.InRange(A75LightingPreview.CyclesPerSecond(3,0),.012,.014);
        Assert.InRange(A75LightingPreview.CyclesPerSecond(3,9),.08,.09);
    }
    [Theory]
    [InlineData(1,2.2)]
    [InlineData(7,3.2)]
    [InlineData(8,2.9)]
    [InlineData(9,1.6)]
    [InlineData(12,1.1)]
    [InlineData(16,2.2)]
    [InlineData(17,1.35)]
    public void SpeedSixMatchesMeasuredCycle(int mode,double seconds)
    {
        Assert.Equal(seconds,(mode is 7 or 17?1:.85)/A75LightingPreview.CyclesPerSecond(mode,5),6);
    }
    [Fact] public void StarsDoNotBlankBetweenColours()
    {
        var draft=new A75Draft{Mode=6,Brightness=9};
        for(int i=0;i<100;i++)
            Assert.All(A75VisualLayout.Keys,k=>Assert.NotEqual(0,A75LightingPreview.Sample(draft,k,i/20.0)));
    }
    [Fact] public void FountainUsesUAsOrigin()
    {
        var draft=new A75Draft{Mode=12,Brightness=9};
        var u=A75VisualLayout.Keys.Single(k=>k.Code=="u");
        Assert.Equal(0xe00000,A75LightingPreview.Sample(draft,u,0));
        Assert.Equal(A75LightingPreview.Sample(draft,u with {X=u.X-1},.2),
                     A75LightingPreview.Sample(draft,u with {X=u.X+1},.2));
    }
    [Fact] public void CenterSurfingMovesInward()
    {
        var draft=new A75Draft{Mode=8,Brightness=9};
        var key=A75VisualLayout.Keys[0];
        var center=key with {X=A75VisualLayout.Width/2-key.Width/2};
        var outer=center with {X=center.X+A75VisualLayout.Width*.1};
        Assert.Equal(A75LightingPreview.Sample(draft,outer,0),
                     A75LightingPreview.Sample(draft,center,.152));
    }
    [Fact] public void LaserOnlyLightsOneRow()
    {
        var draft=new A75Draft{Mode=17,Brightness=9};
        var lit=A75VisualLayout.Keys.Where(k=>A75LightingPreview.Sample(draft,k,.45)!=0);
        Assert.Single(lit.Select(k=>k.Row).Distinct());
        Assert.All(A75VisualLayout.Keys,k=>Assert.Equal(0,A75LightingPreview.Sample(draft,k,.99)));
    }
    [Fact] public void LaserReachesEntireRowBeforeFading()
    {
        var draft=new A75Draft{Mode=17,Brightness=9};
        var lit=A75VisualLayout.Keys.Where(k=>A75LightingPreview.Sample(draft,k,.78)!=0).ToArray();
        Assert.NotEmpty(lit);
        int row=lit[0].Row;
        Assert.Equal(A75VisualLayout.Keys.Count(k=>k.Row==row),lit.Length);
    }
    [Fact] public void WaveSpectrumHasDiagonalColourAndDarkKeys()
    {
        var draft=new A75Draft{Mode=7,Brightness=9};
        var colours=A75VisualLayout.Keys.Select(k=>A75LightingPreview.Sample(draft,k,.23)).ToArray();
        Assert.Contains(0,colours);
        Assert.True(colours.Where(c=>c!=0).Distinct().Count()>3);
    }
    [Fact] public void BreathUsesSameHueWithinOneFadeAndChangesHueBetweenFades()
    {
        var draft=new A75Draft{Mode=4,Brightness=9};var key=A75VisualLayout.Keys[0];
        Assert.Equal(0,A75LightingPreview.Sample(draft,key,0));
        Assert.Equal(0xe00000,A75LightingPreview.Sample(draft,key,.5));
        Assert.Equal(0, A75LightingPreview.Sample(draft,key,.25)&0xffff);
        Assert.NotEqual(0xff0000,A75LightingPreview.Sample(draft,key,1.5));
    }
    [Fact] public void DownwardWaveUsesSameColourWithinEachRow()
    {
        var draft=new A75Draft{Mode=9,Brightness=9};
        foreach(var row in A75VisualLayout.Keys.GroupBy(k=>k.Row))
            Assert.Single(row.Select(k=>A75LightingPreview.Sample(draft,k,.3)).Distinct());
    }
    [Fact] public void EveryAnimatedModeVariesAndNeverChangesPacketPlan()
    {
        foreach(int mode in Enumerable.Range(0,20))
        {
            var draft=new A75Draft{Mode=mode};draft.Colors[A75VisualLayout.Keys[0].LedSlot]=0x123456;
            var before=draft.BuildLighting().Select(Convert.ToHexString).ToArray();
            var frames=Enumerable.Range(0,24).Select(i=>A75VisualLayout.Keys.Select(k=>A75LightingPreview.Sample(draft,k,i/12.0)).ToArray()).ToArray();
            Assert.All(frames,f=>Assert.All(f,c=>Assert.InRange(c,0,0xffffff)));
            if(A75LightingPreview.IsAnimated(mode))Assert.Contains(frames,f=>!f.SequenceEqual(frames[0]));
            Assert.Equal(before,draft.BuildLighting().Select(Convert.ToHexString).ToArray());
            Assert.Single(draft.Colors);Assert.Equal(0x123456,draft.Colors[A75VisualLayout.Keys[0].LedSlot]);
        }
    }
}
