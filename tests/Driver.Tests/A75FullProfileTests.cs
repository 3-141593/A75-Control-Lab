using Driver;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75FullProfileTests
{
    private static ProfileItem Sample()=>new(){Profile=new Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m}).ToArray()},A75Draft=new A75Draft()};
    [Theory]
    [InlineData(3,53)]
    [InlineData(19,59)]
    public void WholeProfileMatchesExistingBuilders(int mode,int count)
    {
        var item=Sample();var draft=item.A75Draft!;draft.Mode=mode;draft.Remaps[2*128+43]=89;
        var plan=A75RgbTrial.PlanFullProfile(item);
        Assert.Equal(count,plan.Length);Assert.True(A75RgbTrial.IsFullProfilePlan(plan));
        Assert.Equal(A75PerformanceTrial.Plan(item.Profile).Select(x=>Convert.ToHexString(x)),plan[..10].Select(x=>Convert.ToHexString(x)));
        Assert.Equal(A75RgbTrial.PlanRemap(draft).Select(x=>Convert.ToHexString(x)),plan[10..52].Select(x=>Convert.ToHexString(x)));
        Assert.Equal(A75RgbTrial.Plan(draft).Select(x=>Convert.ToHexString(x)),plan[52..].Select(x=>Convert.ToHexString(x)));
        plan[10][2]=5;Assert.False(A75RgbTrial.IsFullProfilePlan(plan));
    }
    [Theory]
    [InlineData(false,10)]
    [InlineData(true,52)]
    public void PerformanceExportMatchesManualPlan(bool restoreOrdinaryTables,int count)
    {
        var item=Sample();item.A75Draft!.Remaps[2*128+43]=89;
        var plan=A75RgbTrial.PreviewPerformance(item,restoreOrdinaryTables);
        var expected=restoreOrdinaryTables?A75RgbTrial.PlanFullProfile(item,false):A75PerformanceTrial.Plan(item.Profile);
        Assert.Equal(count,plan.Length);
        Assert.Equal(expected.Select(Convert.ToHexString),plan.Select(Convert.ToHexString));
        Assert.DoesNotContain(plan,p=>p[0]==0xae);
    }
    [Fact] public void EmptyBundledLastWinPlaceholderIsNotPairData()
    {
        var item=Sample();
        var baseline=A75RgbTrial.PlanFullProfile(item);
        item.Profile.RTP=new RapidTriggerPlus{Lw_Temp_list=new[]{Array.Empty<LastWinTriggerKey>()}};
        Assert.Equal(baseline.Select(x=>Convert.ToHexString(x)), A75RgbTrial.PlanFullProfile(item).Select(x=>Convert.ToHexString(x)));
        item.Profile.RTP.Lw_Temp_list=new[]{Array.Empty<LastWinTriggerKey>(),Array.Empty<LastWinTriggerKey>()};
        Assert.True(A75RgbTrial.IsFullProfilePlan(A75RgbTrial.PlanFullProfile(item)));
        item.Profile.RTP.Lw_Temp_list=new[]{new[]{new LastWinTriggerKey{Keyname="a"}}};
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item));
        item.Profile.RTP.Lw_Temp_list=new[]{Array.Empty<LastWinTriggerKey>()};
        item.Profile.RTP.Lw_Open=true;
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item));
    }
    [Theory]
    [InlineData(false,false,false)]
    [InlineData(false,true,false)]
    [InlineData(true,false,true)]
    [InlineData(true,true,false)]
    public void NormalProfileUsesSelectiveWritesOnlyOutsideAdvancedTransition(bool automatic,bool leavingAdvanced,bool expected)
    {
        Assert.Equal(expected,A75RgbTrial.UseSelectiveNormalProfile(automatic,leavingAdvanced));
    }
    [Fact] public void UnsupportedSettingsRejectBeforeTransmission()
    {
        var item=Sample();item.A75Draft=null;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item));
        item=Sample();item.A75Draft!.Remaps[128+92]=-3;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item));
        item=Sample();item.Profile.Settings.LastWinEnabled=true;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item));
        item=Sample();item.RemapProfile=new RemapProfile{LwPairs=new[]{new byte[]{43,44}}};Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item));
        item=Sample();item.A75Draft!.Brightness=10;Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanFullProfile(item));
    }
}
