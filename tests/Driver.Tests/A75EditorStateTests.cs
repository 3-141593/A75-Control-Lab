using Driver;
using WpfApp.Profile;
using Xunit;

public sealed class A75EditorStateTests
{
    [Theory]
    [InlineData(0.0,0.0)] [InlineData(0.1,0.0)] [InlineData(0.19,0.0)]
    [InlineData(0.2,0.2)] [InlineData(1.35,1.35)] [InlineData(2.54,2.54)]
    public void DisplayDeadband(double raw,double expected) => Assert.Equal(expected,A75EditorState.DisplayDepth(raw));

    [Theory]
    [InlineData(0.0,0)] [InlineData(0.19,0)] [InlineData(0.2,20)]
    [InlineData(1.35,135)] [InlineData(2.41,241)] [InlineData(2.54,254)] [InlineData(2.55,255)]
    public void OriginalA75TrackingDisplaysRawByte(double decoded,int expected) => Assert.Equal(expected,A75EditorState.DisplayRawDepth(decoded));

    [Theory]
    [InlineData(0.0,0)] [InlineData(0.19,0)] [InlineData(0.2,8)]
    [InlineData(1.28,50)] [InlineData(1.35,53)] [InlineData(2.41,95)]
    [InlineData(2.54,100)] [InlineData(2.55,100)]
    public void OriginalA75TrackingDisplaysSensorPercent(double decoded,int expected) => Assert.Equal(expected,A75EditorState.DisplaySensorPercent(decoded));

    [Fact] public void UndoPerformanceEditRestoresCleanState()
    {
        var saved=new Driver.Profile();
        var current=new Driver.Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m,KeyName="UI label"}).ToArray()};
        var remap=new RemapProfile{PerSlotHidUsage=new byte[126]};
        Assert.True(A75EditorState.SamePerformance(saved,null,current,remap));
        current.Keys_Array[43].Action_Point=1.5m;
        Assert.False(A75EditorState.SamePerformance(saved,null,current,remap));
        current.Keys_Array[43].Action_Point=2.00m;
        Assert.True(A75EditorState.SamePerformance(saved,null,current,remap));
        current.Settings.RapidTriggerEnabled=true;
        Assert.False(A75EditorState.SamePerformance(saved,null,current,remap));
        current.Settings.RapidTriggerEnabled=false;
        remap.LwPairs=[[70,71]];
        Assert.False(A75EditorState.SamePerformance(saved,null,current,remap));
        remap.LwPairs=[];
        Assert.True(A75EditorState.SamePerformance(saved,null,current,remap));
    }
    [Fact] public void LegacyRtDefaultsCompareEqualAfterUndo()
    {
        var saved=new Driver.Profile { Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=1m}).ToArray() };
        saved.Settings.RapidTriggerEnabled=true;
        var current=saved with { Keys_Array=saved.Keys_Array.Select(k=>k with {}).ToArray() };
        current.Keys_Array[43].Downstroke=.3m; Assert.False(A75EditorState.SamePerformance(saved,null,current,null));
        current.Keys_Array[43].Downstroke=.5m; Assert.True(A75EditorState.SamePerformance(saved,null,current,null));
        current.Keys_Array[43].Upstroke=.4m; Assert.False(A75EditorState.SamePerformance(saved,null,current,null));
        current.Keys_Array[43].Upstroke=.5m; Assert.True(A75EditorState.SamePerformance(saved,null,current,null));
        current.Keys_Array[43].Action_Point=1.8m; Assert.False(A75EditorState.SamePerformance(saved,null,current,null));
        current.Keys_Array[43].Action_Point=1m; Assert.True(A75EditorState.SamePerformance(saved,null,current,null));
    }
    [Fact] public void ToggleRtAndUndoApIsClean()
    {
        var saved=new Driver.Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=1.5m,Downstroke=.34m,Upstroke=.48m}).ToArray()};
        var current=saved with {Settings=saved.Settings with {},Keys_Array=saved.Keys_Array.Select(k=>k with {}).ToArray()};
        current.Settings.RapidTriggerEnabled=true;
        current.Keys_Array[43].Action_Point=1m;
        Assert.NotNull(A75EditorState.PerformanceDifference(current,null,saved,null));
        current.Keys_Array[43].Action_Point=A75EditorState.RestoreDisplayedValue(saved.Keys_Array[43],"ap",1m,1.5m);
        current.Settings.RapidTriggerEnabled=false;
        Assert.Null(A75EditorState.PerformanceDifference(current,null,saved,null));
    }
    [Fact] public void UndoLegacyDisplayedSensitivitiesRestoresRawValues()
    {
        var saved=new KeySetting{Action_Point=1m,Downstroke=.34m,Upstroke=0m};
        Assert.Equal(.34m,A75EditorState.RestoreDisplayedValue(saved,"ds",1m,.3m));
        Assert.Equal(0m,A75EditorState.RestoreDisplayedValue(saved,"us",1m,.5m));
        Assert.Equal(.4m,A75EditorState.RestoreDisplayedValue(saved,"ds",1m,.4m));
        Assert.Equal(.3m,A75EditorState.RestoreDisplayedValue(saved,"ds",.8m,.3m));
        Assert.Equal(.01m,A75EditorState.EffectiveDown(2m,0m));
        Assert.Equal(.5m,A75EditorState.EffectiveUp(0m));
    }
    [Fact] public void EmptyLegacyPairPlaceholdersDoNotMarkProfileDirty()
    {
        var profile=new Driver.Profile();
        var legacy=new RemapProfile{LwPairs=[[],[70,71],[71,70],[70,70]],RdtPairs=[[],[49,50],[49,50]]};
        var clean=new RemapProfile{LwPairs=[[70,71]],RdtPairs=[[49,50]]};
        Assert.True(A75EditorState.SamePerformance(profile,legacy,profile,clean));
    }
    [Fact] public void ActuationChangeClampsOnlyTransmissionCopy()
    {
        var item=new ProfileItem{Profile=new Driver.Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=1.8m,Downstroke=.5m,Upstroke=.5m}).ToArray()}};
        item.Profile.Settings.RapidTriggerEnabled=true;
        var plan=A75EditorState.ForTransmission(item);
        Assert.Equal(.5m,item.Profile.Keys_Array[43].Downstroke);
        Assert.Equal(.2m,plan.Profile.Keys_Array[43].Downstroke);
        Assert.True(A75PerformanceTrial.IsPlan(A75PerformanceTrial.Plan(plan.Profile)));
        item.Profile.Keys_Array[43].Action_Point=2m;
        Assert.Equal(.01m,A75EditorState.ForTransmission(item).Profile.Keys_Array[43].Downstroke);
    }
    [Fact] public void UndoDraftEditRestoresCleanState()
    {
        var saved=new A75Draft(); var current=saved.Copy();
        current.Remaps[128+43]=0x1a;
        Assert.False(A75EditorState.SameDraft(saved,current));
        current.Remaps[128+43]=0x14;
        Assert.True(A75EditorState.SameDraft(saved,current));
        current.Mode=2;
        Assert.False(A75EditorState.SameDraft(saved,current));
        current.Mode=saved.Mode;
        current.Colors[43]=0xff0000;
        Assert.False(A75EditorState.SameDraft(saved,current));
        current.Colors[43]=0;
        Assert.True(A75EditorState.SameDraft(saved,current));
    }
    [Fact] public void InactivePairsAreRetainedLocallyButNotSent()
    {
        var item=new ProfileItem { Profile=new Driver.Profile { Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m}).ToArray() },
            A75Draft=new A75Draft(), RemapProfile=new RemapProfile{LwPairs=[[70,71]],RdtPairs=[[49,50]]} };
        var planItem=A75EditorState.ForTransmission(item);
        Assert.Single(item.RemapProfile!.LwPairs);
        Assert.Single(item.RemapProfile.RdtPairs);
        Assert.Empty(planItem.RemapProfile!.LwPairs);
        Assert.Empty(planItem.RemapProfile.RdtPairs);
        Assert.True(A75RgbTrial.IsFullProfilePlan(A75RgbTrial.PlanFullProfile(planItem)));
        item.Profile.Settings.LastWinEnabled=true;
        Assert.Same(item,A75EditorState.ForTransmission(item));
    }
    [Fact] public void MutableProfileIdentitySurvivesEdit()
    {
        var item=new ProfileItem{Profile=new Driver.Profile()};
        var saved=new Dictionary<ProfileItem,string>(ReferenceEqualityComparer.Instance){{item,"baseline"}};
        item.Profile=new Driver.Profile{Showname="changed"};
        Assert.Equal("baseline",saved[item]);
    }
}
