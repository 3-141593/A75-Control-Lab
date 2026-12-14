namespace Driver;

// Original A75 0x0027: one alphabetic pair only, complete guarded profile sequence.
// First restore the ordinary saved tables (including Fn layers), then use the
// captured default-layer RT+ sequence. No arbitrary macros or legacy transport.
internal static class A75AdvancedTrial
{
    internal static bool Requested(ProfileItem item) => item.Profile.Settings.LastWinEnabled || item.Profile.Settings.ReleaseDualTriggerEnabled;
    private static bool Letter(int slot) => A75CapturedProtocol.IsOrdinarySlot(slot) && A75CapturedProtocol.DefaultUsage(slot) is >=4 and <=29;
    private static int Offset(int slot) => 6+(slot%9)*6;
    private static byte[] Entry(byte[][] remap,int slot) => remap[slot/9].AsSpan(Offset(slot),6).ToArray();
    private static bool Unmodified(byte[][] remap,int slot) => Letter(slot) && Entry(remap,slot).SequenceEqual(new A75CapturedProtocol().Entry(1,slot));
    private static void SetPairEntry(byte[][] remap,int slot,byte kind,byte position) =>
        new byte[]{(byte)slot,0xf8,kind,0,position,1}.CopyTo(remap[slot/9],Offset(slot));

    internal static byte[][] Plan(ProfileItem item,bool includeLighting)
    {
        var s=item.Profile.Settings;
        if(s.LastWinEnabled==s.ReleaseDualTriggerEnabled || !s.RapidTriggerEnabled)
            throw new InvalidOperationException("Enable exactly one advanced mode and global Rapid Trigger.");
        var legacy=item.RemapProfile ?? throw new InvalidOperationException("Add one key pair first.");
        var pairs=s.LastWinEnabled?legacy.LwPairs:legacy.RdtPairs;
        if(pairs.Length!=1 || pairs[0] is not { Length:2 })
            throw new InvalidOperationException("This trial supports exactly one pair. Remove other active pairs first.");
        int first=pairs[0][0],second=pairs[0][1];
        if(first==second || !Letter(first) || !Letter(second))
            throw new InvalidOperationException("The advanced trial accepts two different letter keys only.");
        if(s.LastWinEnabled && first>second)(first,second)=(second,first);
        // Strip only the local pair metadata on a copy for the ordinary
        // builder. All other legacy/remap/mode safeguards still apply.
        var normal=new ProfileItem {
            A75Draft=item.A75Draft,
            Profile=item.Profile with { Settings=s with { LastWinEnabled=false,ReleaseDualTriggerEnabled=false } },
            RemapProfile=legacy with { LwPairs=[],RdtPairs=[] }
        };
        var baseline=A75RgbTrial.PlanFullProfile(normal,includeLighting);
        var overlay=baseline[10..24].Select(p=>p.ToArray()).ToArray();
        if(!Unmodified(overlay,first) || !Unmodified(overlay,second))
            throw new InvalidOperationException("Restore both pair keys' Default-layer mappings first. Unrelated and Fn-layer remaps are preserved.");
        var performance=baseline[..10].Select(p=>p.ToArray()).ToArray();
        performance[0][10]=(byte)(s.LastWinEnabled?1:2);
        SetPairEntry(overlay,first,(byte)(s.LastWinEnabled?0:1),0);
        if(s.LastWinEnabled)SetPairEntry(overlay,second,0,1);
        var tail=new List<byte[]>{Packets.BuildClearRtpUpperPacket()};
        if(s.ReleaseDualTriggerEnabled)
        {
            tail.Add(Packets.BuildPacketRTPAuthority(1));
            tail.Add(Packets.BuildPacketRTPAuthorityDownload(1,A75CapturedProtocol.DefaultUsage(second)));
        }
        return baseline.Concat(performance).Concat(overlay).Concat(tail).ToArray();
    }
    // Reconstruct the permitted overlay from the ordinary validated prefix;
    // reject every other byte change and any unrecognised macro payload.
    internal static bool IsPlan(byte[][] plan)
    {
        foreach(int n in new[]{52,53,59})
        {
            int extra=plan.Length-n;
            if(extra is not (25 or 27) || !A75RgbTrial.IsFullProfilePlan(plan[..n]))continue;
            if(plan.Skip(n).Any(p=>p.Length!=63))continue;
            byte mode=(byte)(extra==25?1:2);
            var expectedPerf=plan[..10].Select(p=>p.ToArray()).ToArray();
            if(expectedPerf[0][8]!=1)continue;
            expectedPerf[0][10]=mode;
            if(!expectedPerf.Zip(plan[n..(n+10)]).All(x=>x.First.SequenceEqual(x.Second)))continue;
            var expected=plan[10..24].Select(p=>p.ToArray()).ToArray();
            var actual=plan[(n+10)..(n+24)];
            var slots=Enumerable.Range(0,126).Where(slot=>!Entry(expected,slot).SequenceEqual(Entry(actual,slot))).ToArray();
            if(slots.Length!=(mode==1?2:1) || slots.Any(slot=>!Unmodified(expected,slot)))continue;
            SetPairEntry(expected,slots[0],(byte)(mode==1?0:1),0);
            if(mode==1)SetPairEntry(expected,slots[1],0,1);
            if(!expected.Zip(actual).All(x=>x.First.SequenceEqual(x.Second)))continue;
            if(!plan[n+24].SequenceEqual(Packets.BuildClearRtpUpperPacket()))continue;
            if(mode==2)
            {
                byte usage=plan[n+26][38];
                if(!Enumerable.Range(0,126).Any(slot=>slot!=slots[0] && Unmodified(plan[10..24],slot) && A75CapturedProtocol.DefaultUsage(slot)==usage))continue;
                if(!plan[n+25].SequenceEqual(Packets.BuildPacketRTPAuthority(1)) || !plan[n+26].SequenceEqual(Packets.BuildPacketRTPAuthorityDownload(1,usage)))continue;
            }
            return true;
        }
        return false;
    }
}
