using Driver;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75MacroTests
{
    [Fact] public void AssignmentSurvivesCopyAndJsonAndRestoresPreviousMapping()
    {
        var draft=new A75Draft();int id=128+43;draft.Remaps[id]=0x1a;
        A75MacroAssignments.Assign(draft,1,43,"macro-1");
        var copy=draft.Copy();Assert.Equal("macro-1",copy.MacroBindings[id].MacroId);
        Assert.Equal(0x68,A75CapturedProtocol.EntryUsage(copy.BuildRemap().Entry(1,43)));
        var loaded=System.Text.Json.JsonSerializer.Deserialize<A75Draft>(System.Text.Json.JsonSerializer.Serialize(copy))!;
        Assert.Equal(copy.MacroBindings[id],loaded.MacroBindings[id]);
        A75MacroAssignments.Remove(loaded,id);Assert.Equal(0x1a,loaded.Remaps[id]);
        Assert.Single(draft.MacroBindings);
    }
    [Fact] public void LayersGetDistinctTriggersAndLimitDoesNotCorruptDraft()
    {
        var draft=new A75Draft();
        var slots=A75VisualLayout.Keys.Where(k=>A75CapturedProtocol.CanEditHidSlot(1,k.RemapSlot)).Take(12).ToArray();
        foreach(var key in slots)A75MacroAssignments.Assign(draft,1,key.RemapSlot,"macro");
        Assert.Equal(12,draft.MacroBindings.Values.Select(b=>b.TriggerUsage).Distinct().Count());
        Assert.Throws<InvalidOperationException>(()=>A75MacroAssignments.Assign(draft,2,43,"another"));
        Assert.Equal(12,draft.MacroBindings.Count);_=draft.BuildRemap();
    }
    [Fact] public void DanglingOrDuplicateTriggerIsRejectedBeforePackets()
    {
        var draft=new A75Draft();A75MacroAssignments.Assign(draft,1,43,"macro");
        draft.Remaps[128+44]=0x68;
        Assert.Throws<ArgumentException>(()=>draft.BuildRemap());
        draft.Remaps.Remove(128+44);draft.Remaps.Remove(128+43);
        Assert.Throws<ArgumentException>(()=>draft.BuildRemap());
    }
    [Fact] public void SwitchingMacroOnSameKeyIsAnUnsavedChangeEvenWithSamePackets()
    {
        var a=new A75Draft();A75MacroAssignments.Assign(a,1,43,"one");var b=a.Copy();
        A75MacroAssignments.Assign(b,1,43,"two");
        Assert.Equal(a.BuildRemap().Snapshot().Select(Convert.ToHexString),b.BuildRemap().Snapshot().Select(Convert.ToHexString));
        Assert.False(WpfApp.Profile.A75EditorState.SameDraft(a,b));
    }
    [Fact] public void EditorRejectsUnbalancedKeysAndInvalidDelays()
    {
        var macro=new A75Macro{Steps=new(){new(){Key=65,Down=true},new(){Key=65,Down=false,DelayMs=17}}};macro.Validate();
        macro.Steps[1].DelayMs=-1;Assert.Throws<ArgumentException>(()=>macro.Validate());
        macro.Steps[1].DelayMs=17;macro.Steps.RemoveAt(1);Assert.Throws<ArgumentException>(()=>macro.Validate());
    }
}
