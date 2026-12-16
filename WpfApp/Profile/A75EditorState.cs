using Driver;

namespace WpfApp.Profile;

internal static class A75EditorState
{
    internal const double DepthNoiseFloorMm = 0.2;
    internal static double DisplayDepth(double mm) => mm < DepthNoiseFloorMm ? 0.0 : mm;
    // The original A75 decoder returns byte / 100. Recover the byte for
    // display without asserting a calibrated physical distance.
    internal static int DisplayRawDepth(double decoded) => (int)Math.Clamp(Math.Round(DisplayDepth(decoded) * 100), 0, 255);
    // Normalize to the reported byte range, not physical switch travel.
    internal static double DisplaySensorFraction(double decoded) => DisplayRawDepth(decoded) / 255.0;
    internal static int DisplaySensorPercent(double decoded) => (int)Math.Round(DisplaySensorFraction(decoded) * 100, MidpointRounding.AwayFromZero);

    private static decimal RoundTenth(decimal v) => Math.Round(v,1,MidpointRounding.AwayFromZero);
    internal static decimal EffectiveDown(decimal ap,decimal ds) => Math.Min(ds==0m ? A75PerformanceTrial.DefaultDownstroke(ap) : ds,Math.Max(.01m,2m-ap));
    internal static decimal EffectiveUp(decimal us) => us==0m ? A75PerformanceTrial.DefaultUpstroke : us;
    internal static string RtBadgeText(decimal ap,decimal ds,decimal us)
    {
        var down=EffectiveDown(ap,ds);var up=EffectiveUp(us);
        return $"↓{(down<.1m?down.ToString("0.00"):RoundTenth(down).ToString("0.0"))} ↑{(up<.1m?up.ToString("0.00"):RoundTenth(up).ToString("0.0"))}";
    }
    // A single-key edit returning to the saved displayed value is an undo,
    // including profiles saved with legacy 0/default or hundredth-mm values.
    // Do not apply this to mixed selections, or to a sensitivity edit at a
    // different AP (where the allowed range and default can differ).
    internal static decimal RestoreDisplayedValue(KeySetting saved,string field,decimal currentAp,decimal edited)
    {
        if(field=="ap") return RoundTenth(saved.Action_Point)==edited ? saved.Action_Point : edited;
        if(currentAp!=saved.Action_Point) return edited;
        if(field=="ds")
        {
            var effective=EffectiveDown(saved.Action_Point,saved.Downstroke);
            var displayed=effective<.1m ? .01m : RoundTenth(effective);
            return displayed==edited ? saved.Downstroke : edited;
        }
        if(field=="us")return RoundTenth(EffectiveUp(saved.Upstroke))==edited ? saved.Upstroke : edited;
        return edited;
    }

    private static (decimal Ap, decimal Ds, decimal Us, decimal? Top, decimal? Bottom) Key(Driver.Profile profile, int slot)
    {
        var keys = profile.Keys_Array;
        var key = keys is not null && slot < keys.Length ? keys[slot] : null;
        var ap=key?.Action_Point ?? 2m;
        var ds=key?.Downstroke ?? 0m; var us=key?.Upstroke ?? 0m;
        return (ap, ds==0m ? A75PerformanceTrial.DefaultDownstroke(ap) : ds, us==0m ? A75PerformanceTrial.DefaultUpstroke : us, key?.TopDeadZone, key?.BottomDeadZone);
    }
    private static byte RemapAt(RemapProfile? remap, int slot) =>
        remap?.PerSlotHidUsage is { } a && slot < a.Length ? a[slot] : (byte)0;
    private static string[] Pairs(byte[][]? pairs, bool unorderedKeys) => (pairs ?? []).Where(p=>p is {Length:2} && p[0]!=p[1])
        .Select(p => Convert.ToHexString(unorderedKeys && p[0] > p[1] ? new byte[]{p[1],p[0]} : p))
        .Distinct().ToArray();

    internal static bool SamePerformance(Driver.Profile a, RemapProfile? ar, Driver.Profile b, RemapProfile? br)
    {
        return PerformanceDifference(a,ar,b,br) is null;
    }

    internal static string? PerformanceDifference(Driver.Profile a, RemapProfile? ar, Driver.Profile b, RemapProfile? br)
    {
        // Tracking is a session diagnostic, never an editable saved mode.
        if ((a.Settings with { KeystrokeTrackingEnabled = false }) != (b.Settings with { KeystrokeTrackingEnabled = false })) return $"modes: current={a.Settings}; saved={b.Settings}";
        foreach (var key in A75VisualLayout.Keys)
        {
            var current=Key(a,key.RemapSlot);var saved=Key(b,key.RemapSlot);
            if(current!=saved)return $"{key.Code} AP/DS/US/dead zones: current={current}; saved={saved}";
        }
        for (int i=0; i<126; i++) if (RemapAt(ar,i) != RemapAt(br,i)) return $"remap slot {i}: current={RemapAt(ar,i)}; saved={RemapAt(br,i)}";
        if(!Pairs(ar?.LwPairs,true).SequenceEqual(Pairs(br?.LwPairs,true)))return "Last Win pairs";
        if(!Pairs(ar?.RdtPairs,false).SequenceEqual(Pairs(br?.RdtPairs,false)))return "RDT pairs";
        return null;
    }

    internal static ProfileItem ForTransmission(ProfileItem item)
    {
        var modes=item.Profile.Settings;
        var remap=item.RemapProfile;
        var profile=item.Profile;
        // AP edits do not erase the user's preferred sensitivity. Clamp only
        // the transmission copy, with the same validated firmware minimum.
        if (modes.RapidTriggerEnabled)
        {
            var keys=profile.Keys_Array.Select(k=>k is not null && k.Downstroke>0 && k.Downstroke<=2m && k.Downstroke==Math.Round(k.Downstroke,2)
                && k.Action_Point>=.2m && k.Action_Point<=2m
                ? k with { Downstroke=Math.Min(k.Downstroke,Math.Max(.01m,2m-k.Action_Point)) } : k).ToArray();
            profile=profile with { Keys_Array=keys };
        }
        if (remap is not null && !modes.LastWinEnabled && !modes.ReleaseDualTriggerEnabled && (remap.LwPairs.Length>0 || remap.RdtPairs.Length>0))
            remap=remap with { LwPairs=[], RdtPairs=[] };
        if (ReferenceEquals(profile,item.Profile) && ReferenceEquals(remap,item.RemapProfile)) return item;
        return new ProfileItem { Profile=profile, A75Draft=item.A75Draft, RemapProfile=remap };
    }

    internal static bool SameDraft(A75Draft a, A75Draft b)
    {
        if(a.MacroBindings.Count!=b.MacroBindings.Count || a.MacroBindings.Any(kv=>!b.MacroBindings.TryGetValue(kv.Key,out var value)||kv.Value!=value))return false;
        // Keep stored preferences even when the current effect doesn't use them.
        if (a.Mode != b.Mode || a.Speed != b.Speed || a.Brightness != b.Brightness ||
            a.DisplayBrightness() != b.DisplayBrightness() || a.Palette != b.Palette) return false;
        // Missing custom colours are black, and explicit factory remaps are
        // equivalent to removing the override. Compare actual remap bytes.
        if (a.Colors.Keys.Union(b.Colors.Keys).Any(k => a.Colors.GetValueOrDefault(k) != b.Colors.GetValueOrDefault(k))) return false;
        var ap=a.BuildRemap().Snapshot(); var bp=b.BuildRemap().Snapshot();
        return ap.Length==bp.Length && ap.Zip(bp).All(p => p.First.SequenceEqual(p.Second));
    }
}
