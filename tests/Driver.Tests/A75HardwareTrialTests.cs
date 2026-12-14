using Driver;
using Xunit;
using System.Text.Json;
namespace DrunkDeer.Tests;

public sealed class A75HardwareTrialTests
{
    [Fact] public void DisplayScalesPreserveWireBoundsAndLegacyProfiles()
    {
        Assert.Equal(new[]{1,2,3,4,5,5,6,7,8,9},Enumerable.Range(1,10).Select(A75SliderScale.BrightnessToWire).ToArray());
        Assert.Equal(Enumerable.Range(0,10).ToArray(),Enumerable.Range(1,10).Select(A75SliderScale.SpeedToWire).ToArray());
        for(int wire=1;wire<=9;wire++)
        {
            var legacy=new A75Draft{Brightness=wire};
            Assert.Equal(wire,A75SliderScale.BrightnessToWire(legacy.DisplayBrightness()));
            Assert.Equal(wire,legacy.BuildLighting()[0][6]);
        }
        var draft=new A75Draft();draft.SetDisplayBrightness(6);draft.Speed=A75SliderScale.SpeedToWire(10);
        var roundTrip=JsonSerializer.Deserialize<A75Draft>(JsonSerializer.Serialize(draft))!;
        Assert.Equal(6,roundTrip.DisplayBrightness());Assert.Equal(5,roundTrip.Brightness);Assert.Equal(9,roundTrip.Speed);
        Assert.Equal(10,A75RgbTrial.CapturedSettings(roundTrip).DisplayBrightness());
        Assert.Throws<ArgumentOutOfRangeException>(()=>A75SliderScale.BrightnessToWire(0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>A75SliderScale.SpeedToWire(11));
    }
    [Fact] public void TrialRemapUsesCapturedTableAndRejectsProtectedSlots()
    {
        var d=new A75Draft();d.Remaps[2*128+43]=0x59;d.Remaps[3*128+64]=0x59;
        var p=A75RgbTrial.PlanRemap(d);Assert.Equal(42,p.Length);
        Assert.Equal(d.BuildRemap().Snapshot().Select(x=>Convert.ToHexString(x)),p.Select(x=>Convert.ToHexString(x)));
        for(int i=0;i<42;i++){
            Assert.Equal(new byte[]{0xa0,2,4,(byte)(i%14+1),14,(byte)(i/14+1)},p[i][..6]);
            Assert.Equal(new byte[]{0xa5,0,0},p[i][60..]);
        }
        d.Remaps[128+116]=0x04;Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanRemap(d));
    }
    [Fact] public void GuardedRemapAndActuationAvailableButOfflineStillLocked()
    {
        Assert.True(A75RgbTrial.RemapWritesEnabled);
        Assert.True(A75RgbTrial.PerformanceWritesEnabled);
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.ApplyRemap(new A75Draft()));
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.ApplyActuation(new Profile()));
    }
    [Theory]
    [InlineData(-2)]
    [InlineData(-3)]
    public void LegacyAdditionalFnCanBeRemovedButNotPlannedForHardware(int usage)
    {
        var d=new A75Draft();d.Remaps[128+92]=usage;d.Remaps[256+43]=0x59;d.Colors[43]=0xff0000;
        Assert.True(d.HasAdditionalFnAssignments);
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanRemap(d));
        var copy=d.Copy();Assert.Equal(1,copy.RemoveAdditionalFnAssignments());
        Assert.False(copy.HasAdditionalFnAssignments);Assert.True(d.HasAdditionalFnAssignments);
        Assert.Equal(0x59,copy.Remaps[256+43]);Assert.Equal(0xff0000,copy.Colors[43]);
        Assert.Equal("5CFC00100000",Convert.ToHexString(copy.BuildRemap().Entry(1,92)));
        Assert.Equal(42,A75RgbTrial.PlanRemap(copy).Length);
    }
    [Theory]
    [InlineData(3,0)] [InlineData(3,44)] [InlineData(3,92)] [InlineData(1,116)] [InlineData(3,117)] [InlineData(2,1)]
    public void ReservedOrSpecialRemapsAreBlocked(int layer,int slot)
    {
        Assert.False(A75RgbTrial.CanEditRemap(layer,slot));
        var d=new A75Draft();d.Remaps[layer*128+slot]=0x04;
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanRemap(d));
    }
    [Fact] public void StandardRemapsCoverEveryPhysicalSwitchExceptProtectedShortcuts()
    {
        foreach(var k in A75VisualLayout.Keys)
        foreach(int layer in Enumerable.Range(1,3))
        {
            bool allowed=k.Code is not ("fn" or "fn2") && !(layer==3 && k.Code is ("esc" or "w" or "m"));
            Assert.Equal(allowed,A75RgbTrial.CanEditRemap(layer,k.RemapSlot));
            if(!allowed)continue;
            var draft=new A75Draft();draft.Remaps[layer*128+k.RemapSlot]=0x04;
            var plan=A75RgbTrial.PlanRemap(draft);
            int packet=(layer-1)*14+k.RemapSlot/9,offset=6+k.RemapSlot%9*6;
            var expected=A75CapturedProtocol.Baseline();
            new byte[]{(byte)k.RemapSlot,0xfc,0,4,0,0}.CopyTo(expected[packet],offset);
            Assert.Equal(expected.Select(Convert.ToHexString),plan.Select(Convert.ToHexString));
            var builder=draft.BuildRemap();builder.Restore(layer,k.RemapSlot);
            Assert.Equal(A75CapturedProtocol.Baseline().Select(Convert.ToHexString),builder.Snapshot().Select(Convert.ToHexString));
        }
    }
    [Fact] public void ModifierDestinationsUseCapturedRepresentations()
    {
        foreach(int slot in new[]{84,97,105,106,107,115})
        {
            var p=new A75CapturedProtocol();int usage=A75CapturedProtocol.DestinationUsage(slot);
            byte[] expected=p.Entry(1,slot);expected[0]=43;
            p.AssignHid(1,43,(byte)usage);
            Assert.Equal(expected,p.Entry(1,43));
            Assert.Equal(usage,A75CapturedProtocol.EntryUsage(p.Entry(1,43)));
        }
    }
    [Theory]
    [InlineData(0x32,0,0x32)]
    [InlineData(0x64,0,0x64)]
    [InlineData(0x65,0,0x65)]
    [InlineData(0xe4,8,0)]
    public void ExpandedKeyboardDestinationsRoundTripAcrossLayers(int usage,int mask,int code)
    {
        foreach(int layer in Enumerable.Range(1,3))
        {
            var draft=new A75Draft();draft.Remaps[layer*128+43]=usage;
            var plan=A75RgbTrial.PlanRemap(draft);
            byte[] expectedEntry=[43,0xfc,(byte)mask,(byte)code,0,0];
            var expected=A75CapturedProtocol.Baseline();
            expectedEntry.CopyTo(expected[(layer-1)*14+43/9],6+43%9*6);
            Assert.Equal(expected.Select(Convert.ToHexString),plan.Select(Convert.ToHexString));
            var builder=draft.BuildRemap();
            Assert.Equal(usage,A75CapturedProtocol.EntryUsage(builder.Entry(layer,43)));
            builder.Restore(layer,43);
            Assert.Equal(A75CapturedProtocol.Baseline().Select(Convert.ToHexString),builder.Snapshot().Select(Convert.ToHexString));
        }
    }
    [Theory]
    [InlineData(0xb5)] [InlineData(0xb6)] [InlineData(0xcd)] [InlineData(0xe9)] [InlineData(0xea)]
    public void ConsumerUsagesAreNotMistakenForKeyboardUsages(int usage)
    {
        Assert.False(A75CapturedProtocol.IsSupportedHidUsage(usage));
        var draft=new A75Draft();draft.Remaps[128+43]=usage;
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanRemap(draft));
    }
    [Fact] public void MultimediaCaptureMatchesAllSevenAssignments()
    {
        int[] commands=[0x90,0x91,0x95,0x96,0x92,0x93,0x94];
        var draft=new A75Draft();var expected=A75CapturedProtocol.Baseline();
        for(int i=0;i<commands.Length;i++)
        {
            int slot=43+i;draft.Remaps[256+slot]=0x100+commands[i];
            new byte[]{(byte)slot,(byte)commands[i],0,0,0,0}.CopyTo(expected[14+slot/9],6+slot%9*6);
        }
        Assert.Equal(expected.Select(Convert.ToHexString),A75RgbTrial.PlanRemap(draft).Select(Convert.ToHexString));
        var restored=JsonSerializer.Deserialize<A75Draft>(JsonSerializer.Serialize(draft))!.BuildRemap();
        for(int i=0;i<commands.Length;i++)Assert.Equal(0x100+commands[i],A75CapturedProtocol.EntryUsage(restored.Entry(2,43+i)));
    }
    [Theory] [InlineData(0x18f)] [InlineData(0x197)] [InlineData(0x90)]
    public void UnknownMediaCommandsAreRejected(int usage)
    {
        var d=new A75Draft();d.Remaps[256+43]=usage;
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanRemap(d));
    }
    [Fact] public void MediaRemapsKeepReservedSlotsProtected()
    {
        var d=new A75Draft();d.Remaps[384+92]=0x190;
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanRemap(d));
    }
    [Fact] public void EveryOrdinaryKeyRejectsAdditionalFnDestinationsInEveryLayer()
    {
        var slots=Enumerable.Range(0,126).Where(A75CapturedProtocol.IsOrdinarySlot).ToArray();
        Assert.NotEmpty(slots);
        foreach(int layer in Enumerable.Range(1,3))
        foreach(int slot in slots)
        foreach(int usage in new[]{-2,-3})
        {
            var draft=new A75Draft();draft.Remaps[layer*128+slot]=usage;
            Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanRemap(draft));
            Assert.Equal(1,draft.RemoveAdditionalFnAssignments());
            Assert.Empty(draft.Remaps);
            Assert.Equal(42,A75RgbTrial.PlanRemap(draft).Length);
        }
    }
    [Theory]
    [InlineData("m")] [InlineData("w")] [InlineData("esc")] [InlineData("tab")]
    [InlineData("left")] [InlineData("right")] [InlineData("up")] [InlineData("down")]
    public void DocumentedFn2ShortcutCollisionsRequireExplicitOverride(string code)
    {
        int slot=A75VisualLayout.Keys.Single(k=>k.Code==code).RemapSlot;
        Assert.NotNull(A75FnPermissions.RiskReason(slot,-3));
        Assert.Null(A75FnPermissions.RiskReason(slot,-2));
        var d=new A75Draft();d.Remaps[128+slot]=-3;
        Assert.Single(A75FnPermissions.DraftRisks(d));
        Assert.False(A75FnPermissions.CanAssign(1,slot,-3,A75FnPermission.Disabled));
        Assert.False(A75FnPermissions.CanAssign(1,slot,-3,A75FnPermission.Guarded));
        Assert.True(A75FnPermissions.CanAssign(1,slot,-3,A75FnPermission.OverrideKnownRisks));
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanRemap(d,A75FnPermission.Guarded));
        var plan=A75RgbTrial.PlanRemap(d,A75FnPermission.OverrideKnownRisks);
        Assert.Equal(new byte[]{(byte)slot,0xfe,0x80,0,0,0},plan[slot/9].AsSpan(6+(slot%9)*6,6).ToArray());
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanRemap(d));
    }
    [Fact] public void PermissionMatrixKeepsOriginalSpecialKeysAndNonDefaultLayersProtected()
    {
        foreach(int layer in Enumerable.Range(1,3))
        foreach(int slot in Enumerable.Range(0,126))
        foreach(int usage in new[]{-2,-3})
        {
            bool eligible=layer==1 && A75CapturedProtocol.IsOrdinarySlot(slot);
            bool risky=A75FnPermissions.RiskReason(slot,usage)!=null;
            Assert.False(A75FnPermissions.CanAssign(layer,slot,usage,A75FnPermission.Disabled));
            Assert.Equal(eligible&&!risky,A75FnPermissions.CanAssign(layer,slot,usage,A75FnPermission.Guarded));
            Assert.Equal(eligible,A75FnPermissions.CanAssign(layer,slot,usage,A75FnPermission.OverrideKnownRisks));
            if(!eligible)
            {
                var d=new A75Draft();d.Remaps[layer*128+slot]=usage;
                Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanRemap(d,A75FnPermission.OverrideKnownRisks));
            }
        }
        int k=A75VisualLayout.Keys.Single(x=>x.Code=="k").RemapSlot;
        foreach(int usage in new[]{-2,-3})
        {
            var d=new A75Draft();d.Remaps[128+k]=usage;
            Assert.Empty(A75FnPermissions.DraftRisks(d));
            Assert.Equal(42,A75RgbTrial.PlanRemap(d,A75FnPermission.Guarded).Length);
            Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanRemap(d));
        }
    }
    [Fact] public void ActuationOnlyMatchesThreeCapturedReportsAndBlocksRt()
    {
        var profile=new Profile{Keys_Array=Enumerable.Range(0,126).Select(_=>new KeySetting{Action_Point=2m}).ToArray()};
        profile.Keys_Array[43].Action_Point=1.3m;
        var plan=A75RgbTrial.PlanActuation(profile);
        Assert.Equal(3,plan.Length);
        byte[] first=Enumerable.Repeat((byte)200,63).ToArray();first[0]=0xb6;first[1]=1;first[2]=0;first[3]=0;first[47]=130;
        byte[] second=Enumerable.Repeat((byte)200,63).ToArray();second[0]=0xb6;second[1]=1;second[2]=0;second[3]=1;
        byte[] third=new byte[63];third[0]=0xb6;third[1]=1;third[3]=2;Array.Fill(third,(byte)200,4,8);
        Assert.Equal(first,plan[0]);Assert.Equal(second,plan[1]);Assert.Equal(third,plan[2]);
        Assert.True(A75RgbTrial.IsActuationPlan(plan));
        foreach(int invalid in new[]{0,19,21,201,255})
        {
            var bad=plan.Select(x=>x.ToArray()).ToArray();bad[0][4]=(byte)invalid;
            Assert.False(A75RgbTrial.IsActuationPlan(bad));
        }
        var other=plan.Select(x=>x.ToArray()).ToArray();other[0][1]=4;
        Assert.False(A75RgbTrial.IsActuationPlan(other));
        other=plan.Select(x=>x.ToArray()).ToArray();other[2][12]=1;
        Assert.False(A75RgbTrial.IsActuationPlan(other));
        Assert.False(A75RgbTrial.IsActuationPlan(plan.Take(2).ToArray()));
        profile.Settings.AutoMatchMode=0;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanActuation(profile));
        profile.Settings.AutoMatchMode=255;profile.Settings.LastWinReplaceEnabled=true;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanActuation(profile));
        profile.Settings.LastWinReplaceEnabled=false;
        profile.Settings.RapidTriggerEnabled=true;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanActuation(profile));
        profile.Settings.RapidTriggerEnabled=false;profile.Keys_Array[43].Upstroke=.1m;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.PlanActuation(profile));
        profile.Keys_Array[43].Upstroke=0;profile.Keys_Array[43].Action_Point=2.1m;Assert.Throws<ArgumentException>(()=>A75RgbTrial.PlanActuation(profile));
        Assert.False(A75Safety.LiveEnabled);
    }
}
