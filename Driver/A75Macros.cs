namespace Driver;

public sealed record A75MacroStep
{
    public int Key { get; set; } = 65;
    public bool Down { get; set; } = true;
    public bool Extended { get; set; }
    public int DelayMs { get; set; }
    public A75MacroStep Copy() => this with { };
}
public enum A75MacroPlayback { Once, RepeatWhileHeld, Toggle }
public sealed record A75Macro
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New macro";
    public bool Hidden { get; set; }
    public bool IncludeInitialDelay { get; set; }
    public A75MacroPlayback Playback { get; set; }
    public List<A75MacroStep> Steps { get; set; } = new();
    public A75Macro Copy() => this with { Steps=Steps.Select(s=>s.Copy()).ToList() };
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(Name) || Name.Length>80)throw new ArgumentException("Enter a macro name (1–80 characters).");
        if(!Enum.IsDefined(Playback))throw new ArgumentException("Unknown playback mode.");
        if(Steps is null || Steps.Count is <1 or >2000)throw new ArgumentException("A macro needs 1–2000 events.");
        var held=new HashSet<(int,bool)>();
        foreach(var s in Steps)
        {
            if(s.Key is <8 or >254 || s.Key==0x7b)throw new ArgumentException("Choose a keyboard key. F12 is reserved for stopping macros.");
            if(s.DelayMs is <0 or >600000)throw new ArgumentException("Each delay must be between 0 and 600000 milliseconds.");
            var key=(s.Key,s.Extended);
            if(s.Down){if(!held.Add(key))throw new ArgumentException("A key has two Down events without an Up event.");}
            else if(!held.Remove(key))throw new ArgumentException("An Up event has no matching Down event.");
        }
        if(held.Count!=0)throw new ArgumentException("Every Down event needs a matching Up event.");
        if(Steps.Sum(s=>(long)s.DelayMs)>600000)throw new ArgumentException("One playback must last no more than ten minutes.");
    }
}
public sealed record A75MacroBinding
{
    public string MacroId { get; set; } = "";
    public int TriggerUsage { get; set; }
    public int? PreviousUsage { get; set; }
}
public static class A75MacroAssignments
{
    public static void Assign(A75Draft draft,int layer,int slot,string macroId)
    {
        if(!A75CapturedProtocol.CanEditHidSlot(layer,slot))throw new ArgumentException("This key is protected.");
        if(string.IsNullOrWhiteSpace(macroId))throw new ArgumentException("Select a macro.");
        int id=layer*128+slot;
        draft.MacroBindings.TryGetValue(id,out var old);
        var used=draft.Remaps.Where(kv=>kv.Key!=id).Select(kv=>kv.Value).ToHashSet();
        int usage=old?.TriggerUsage??Enumerable.Range(0x68,12).FirstOrDefault(u=>!used.Contains(u));
        if(usage==0)throw new InvalidOperationException("All twelve macro trigger keys (F13–F24) are in use in this profile.");
        int? previous=old?.PreviousUsage;
        if(old is null && draft.Remaps.TryGetValue(id,out int value))previous=value;
        draft.MacroBindings[id]=new(){MacroId=macroId,TriggerUsage=usage,PreviousUsage=previous};
        draft.Remaps[id]=usage;
    }
    public static void Remove(A75Draft draft,int id)
    {
        if(!draft.MacroBindings.Remove(id,out var old))return;
        if(draft.Remaps.GetValueOrDefault(id)==old.TriggerUsage)
        {if(old.PreviousUsage is int usage)draft.Remaps[id]=usage;else draft.Remaps.Remove(id);}
    }
    public static void Validate(A75Draft draft)
    {
        var seen=new HashSet<int>();
        foreach(var (id,b) in draft.MacroBindings)
        {
            if(b is null || string.IsNullOrWhiteSpace(b.MacroId) || b.TriggerUsage is <0x68 or >0x73 || !seen.Add(b.TriggerUsage)
                || !draft.Remaps.TryGetValue(id,out int usage) || usage!=b.TriggerUsage
                || !A75CapturedProtocol.CanEditHidSlot(id/128,id%128))
                throw new ArgumentException("Invalid or conflicting macro assignment. Restore that key and assign the macro again.");
            if(draft.Remaps.Any(kv=>kv.Key!=id && kv.Value==usage))throw new ArgumentException("A macro trigger conflicts with another remapped key.");
        }
    }
}
