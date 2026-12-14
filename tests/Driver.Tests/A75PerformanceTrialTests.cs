using Driver;
using Xunit;
using System.Text.Json;
namespace DrunkDeer.Tests;

public sealed class A75PerformanceTrialTests
{
    private static readonly Dictionary<string,string[]> Fixtures=JsonSerializer.Deserialize<Dictionary<string,string[]>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"A75PerformanceFixtures.json")))!;
    private static Profile Make(decimal ap=1m) {
        var p=new Profile { Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m,Downstroke=.01m,Upstroke=.01m}).ToArray() };
        p.Settings.RapidTriggerEnabled=true;
        p.Keys_Array[43].Action_Point=ap;p.Keys_Array[43].Downstroke=.30m;p.Keys_Array[43].Upstroke=.50m;return p;
    }
    [Theory]
    [InlineData(100,"rt-q-1mm")]
    [InlineData(50,"rt-q-05mm")]
    public void OrdinaryRtMatchesCapturedTables(int raw,string label)
    {
        var plan=A75PerformanceTrial.Plan(Make(raw/100m));
        Assert.True(A75PerformanceTrial.IsPlan(plan));
        Assert.Equal(Fixtures[label],plan.Select(x=>Convert.ToHexString(x)).ToArray());
        Assert.Equal(Fixtures["rt-off"][0],Convert.ToHexString(A75PerformanceTrial.Switch(false)));
    }
    [Fact] public void RefusesUnverifiedModesAndValues()
    {
        var p=Make();p.Settings.LastWinEnabled=true;Assert.Throws<InvalidOperationException>(()=>A75PerformanceTrial.Plan(p));
        p.Settings.LastWinEnabled=false;p.Settings.ReleaseDualTriggerEnabled=true;Assert.Throws<InvalidOperationException>(()=>A75PerformanceTrial.Plan(p));
        p.Settings.ReleaseDualTriggerEnabled=false;p.Settings.KeystrokeTrackingEnabled=true;Assert.Throws<InvalidOperationException>(()=>A75PerformanceTrial.Plan(p));
        p.Settings.KeystrokeTrackingEnabled=false;p.Keys_Array[43].Downstroke=0;Assert.Equal(50,A75PerformanceTrial.Plan(p)[4][47]);
        p.Keys_Array[43].Downstroke=1.01m;Assert.Throws<ArgumentException>(()=>A75PerformanceTrial.Plan(p));
        p.Keys_Array[43].Downstroke=.301m;Assert.Throws<ArgumentException>(()=>A75PerformanceTrial.Plan(p));
        p.Keys_Array[43].Downstroke=0;p.Settings.RapidTriggerEnabled=false;
        var plan=A75PerformanceTrial.Plan(p);Assert.True(A75PerformanceTrial.IsPlan(plan));Assert.Equal(1,plan[4][47]);
        plan[0][10]=2;Assert.False(A75PerformanceTrial.IsPlan(plan));
        plan=A75PerformanceTrial.Plan(Make());plan[9][12]=1;Assert.False(A75PerformanceTrial.IsPlan(plan));
        plan=A75PerformanceTrial.Plan(Make());plan[4][47]=101;Assert.False(A75PerformanceTrial.IsPlan(plan));
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.ApplyPerformance(Make()));
    }
    [Theory]
    [InlineData(20,50)] [InlineData(100,50)] [InlineData(170,30)] [InlineData(200,1)]
    public void GlobalRtSuppliesMissingDistances(int ap, int expected)
    {
        var p=Make(ap/100m); p.Keys_Array[43].Downstroke=0; p.Keys_Array[43].Upstroke=0;
        var plan=A75PerformanceTrial.Plan(p);
        Assert.True(A75PerformanceTrial.IsPlan(plan)); Assert.Equal(expected,plan[4][47]); Assert.Equal(50,plan[7][47]);
        Assert.Equal(0m,p.Keys_Array[43].Downstroke); // preserve saved legacy data
        p.Settings.RapidTriggerEnabled=false; Assert.Equal(1,A75PerformanceTrial.Plan(p)[4][47]);
    }
    [Fact] public void DepthRequiresCompleteOrderedFramesAndUsesHundredths()
    {
        Assert.Equal(Fixtures["tracking-start"][0],Convert.ToHexString(A75PerformanceTrial.TrackingRequest(true)));
        Assert.Equal(Fixtures["tracking-stop"][0],Convert.ToHexString(A75PerformanceTrial.TrackingRequest(false)));
        var f=Fixtures["depth-idle"].Select(x=>A75RgbTrial.Frame(Convert.FromHexString(x))).ToArray();
        var depths=A75PerformanceTrial.ParseDepthCycle(f);Assert.Equal(126,depths.Length);
        for(int slot=0;slot<126;slot++)Assert.Equal(f[slot/59][5+slot%59]/100.0,depths[slot]);
        f[0][48]=241;f[1][10]=242;f[2][5]=254;
        depths=A75PerformanceTrial.ParseDepthCycle(f);Assert.Equal(2.41,depths[43]);Assert.Equal(2.42,depths[64]);Assert.Equal(2.54,depths[118]);
        Assert.Throws<ArgumentException>(()=>A75PerformanceTrial.ParseDepthCycle(f.Take(2).ToArray()));
        Assert.Throws<InvalidOperationException>(()=>A75PerformanceTrial.ParseDepthCycle(new[]{f[1],f[0],f[2]}));
        f[2][13]=1;Assert.Throws<InvalidOperationException>(()=>A75PerformanceTrial.ParseDepthCycle(f));
    }
}
