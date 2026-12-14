using Driver;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75SectionCacheTests
{
    private static byte[][] Plan(int ap=1,int remap=2,int rgb=3,bool global=false,bool custom=false) =>
        Enumerable.Repeat((byte)ap,10).Concat(Enumerable.Repeat((byte)remap,42))
            .Concat(Enumerable.Repeat((byte)rgb,global?0:custom?7:1)).Select(v=>new[]{v}).ToArray();
    private static int Count((A75Section Section,byte[][] Packets)[] sections) => sections.Sum(s=>s.Packets.Length);
    [Fact] public void OnlyChangedWholeSectionsAreSent()
    {
        var cache=new A75SectionCache();var baseline=Plan();
        Assert.Equal(53,Count(cache.Select(baseline,true)));
        foreach(var s in cache.Select(baseline,true))cache.Remember(s.Section,s.Packets);
        Assert.Equal(0,Count(cache.Select(Plan(),true)));
        Assert.Equal(1,Count(cache.Select(Plan(rgb:4),true)));
        Assert.Equal(7,Count(cache.Select(Plan(custom:true),true)));
        Assert.Equal(10,Count(cache.Select(Plan(ap:5),true)));
        Assert.Equal(53,Count(cache.Select(Plan(remap:6),true)));
        Assert.Equal(59,Count(cache.Select(Plan(remap:6,custom:true),true)));
        Assert.Equal(52,Count(cache.Select(Plan(remap:6,global:true),true)));
        Assert.Equal(52,Count(cache.Select(Plan(ap:5,remap:6,global:true),true)));
        Assert.Equal(0,Count(cache.Select(Plan(rgb:9,global:true),true)));
        Assert.Equal(53,Count(cache.Select(baseline,false)));
        cache.Forget(A75Section.Performance);Assert.Equal(10,Count(cache.Select(baseline,true)));
        cache.Clear();Assert.Equal(53,Count(cache.Select(baseline,true)));
    }
    [Fact] public void SavedPacketBytesAreCopiedAndManualLightingUpdatesOnlyLighting()
    {
        var cache=new A75SectionCache();var plan=Plan();
        foreach(var s in cache.Select(plan,true))cache.Remember(s.Section,s.Packets);
        plan[52][0]=9;
        Assert.Equal(1,Count(cache.Select(plan,true)));
        cache.Remember(A75Section.Lighting,plan[52..]);
        Assert.Equal(0,Count(cache.Select(plan,true)));
        Assert.Equal(1,Count(cache.Select(Plan(),true)));
    }
    [Fact] public void RealPacketBuildersSelectOnlyTheChangedFamily()
    {
        var item=new ProfileItem{Profile=new Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m}).ToArray()},A75Draft=new A75Draft{Mode=2,Palette=1}};
        var cache=new A75SectionCache();var initial=A75RgbTrial.PlanFullProfile(item);
        foreach(var s in cache.Select(initial,true))cache.Remember(s.Section,s.Packets);
        item.A75Draft!.Palette=2;
        var lighting=cache.Select(A75RgbTrial.PlanFullProfile(item),true);
        Assert.Equal(A75Section.Lighting,Assert.Single(lighting).Section);Assert.Equal(1,Count(lighting));
        cache.Remember(lighting[0].Section,lighting[0].Packets);
        item.Profile.Keys_Array[43].Action_Point=1.5m;
        var performance=cache.Select(A75RgbTrial.PlanFullProfile(item),true);
        Assert.Equal(A75Section.Performance,Assert.Single(performance).Section);Assert.Equal(10,Count(performance));
        cache.Remember(performance[0].Section,performance[0].Packets);
        item.A75Draft.Remaps[2*128+43]=89;
        var remap=cache.Select(A75RgbTrial.PlanFullProfile(item),true);
        Assert.Equal(new[]{A75Section.Performance,A75Section.Remap,A75Section.Lighting},remap.Select(s=>s.Section).ToArray());
        Assert.Equal(53,Count(remap));
        foreach(var section in remap)cache.Remember(section.Section,section.Packets);
        Assert.Empty(cache.Select(A75RgbTrial.PlanFullProfile(item),true));
        item.A75Draft.Mode=19;
        Assert.Equal(7,Count(cache.Select(A75RgbTrial.PlanFullProfile(item),true)));
        Assert.Empty(cache.Select(A75RgbTrial.PlanFullProfile(item,false),true));
    }
    [Fact] public void RemapChangesReplayCompleteApplicableSequenceInOriginalOrder()
    {
        var cache=new A75SectionCache();var baseline=Plan();
        foreach(var s in cache.Select(baseline,true))cache.Remember(s.Section,s.Packets);
        var target=Plan(remap:6,rgb:4);
        var selected=cache.Select(target,true);
        Assert.Equal(target.Select(x=>Convert.ToHexString(x)),selected.SelectMany(s=>s.Packets).Select(x=>Convert.ToHexString(x)));
        foreach(var s in selected)cache.Remember(s.Section,s.Packets);
        Assert.Empty(cache.Select(target,true));
        Assert.Equal(1,Count(cache.Select(Plan(remap:6,rgb:5),true)));
        cache.Forget(A75Section.Remap);
        Assert.Equal(52,Count(cache.Select(Plan(remap:6,global:true),true)));
    }
    [Fact] public void GlobalPlanOmitsLightingButKeepsOtherValidation()
    {
        var item=new ProfileItem{Profile=new Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m}).ToArray()},A75Draft=new A75Draft()};
        var full=A75RgbTrial.PlanFullProfile(item);var global=A75RgbTrial.PlanFullProfile(item,false);
        Assert.Equal(52,global.Length);Assert.True(A75RgbTrial.IsFullProfilePlan(global));
        Assert.Equal(full[..52].Select(x=>Convert.ToHexString(x)),global.Select(x=>Convert.ToHexString(x)));
        item.Profile.Settings.LastWinEnabled=true;
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanFullProfile(item,false));
    }
    [Theory]
    [InlineData(52,1560,885)]
    [InlineData(53,1590,915)]
    [InlineData(59,1770,1005)]
    public void FastTimingPreservesBoundaryPauses(int count,int safe,int fast)
    {
        Assert.Equal(safe,Enumerable.Range(1,count).Sum(n=>A75RgbTrial.ProfilePacketDelayMs(true,false,n,count)));
        Assert.Equal(fast,Enumerable.Range(1,count).Sum(n=>A75RgbTrial.ProfilePacketDelayMs(true,true,n,count)));
        foreach(int n in new[]{1,4,7,10,24,38,52,count})
            Assert.Equal(30,A75RgbTrial.ProfilePacketDelayMs(true,true,n,count));
        Assert.Equal(15,A75RgbTrial.ProfilePacketDelayMs(false,true,1,1));
        Assert.Equal(15,A75RgbTrial.ProfilePacketDelayMs(false,false,1,1));
    }
}
