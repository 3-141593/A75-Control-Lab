namespace Driver;

// Original A75 0x0027 only. Ordinary RT and depth polling, never pair/macro writes.
public static class A75PerformanceTrial
{
    // Legacy profiles used zero as a local RT-off marker. The original A75
    // exposes one global switch; fill missing distances with valid defaults.
    public static decimal DefaultDownstroke(decimal ap) => Math.Min(.5m, Math.Max(.01m, 2m-ap));
    public const decimal DefaultUpstroke = .5m;
    internal static byte[][] Plan(Profile profile)
    {
        if(profile.Keys_Array is null || profile.Keys_Array.Length!=126)
            throw new ArgumentException("Expected a complete 126-slot performance profile.");
        var s=profile.Settings;
        if(s.LastWinEnabled || s.ReleaseDualTriggerEnabled || s.RTMatchEnabled || s.TurboEnabled || s.LastWinReplaceEnabled || s.AutoMatchMode!=255 || s.KeystrokeTrackingEnabled)
            throw new InvalidOperationException("Turn off tracking, Last Win, RDT, Turbo and other advanced modes before applying ordinary Rapid Trigger settings.");
        var ap=Enumerable.Repeat((byte)200,126).ToArray();
        var ds=Enumerable.Repeat((byte)1,126).ToArray();
        var us=Enumerable.Repeat((byte)1,126).ToArray();
        foreach(var physical in A75VisualLayout.Keys)
        {
            int slot=physical.RemapSlot;
            var k=profile.Keys_Array[slot] ?? throw new ArgumentException("Missing physical key setting.");
            if(k.Action_Point<.2m || k.Action_Point>2m || k.Action_Point!=Math.Round(k.Action_Point,1))
                throw new ArgumentException($"{physical.Code}: actuation must be 0.2–2.0 mm in 0.1 mm steps.");
            ap[slot]=(byte)(k.Action_Point*100);
            if(k.Downstroke<0 || k.Downstroke>2 || k.Upstroke<0 || k.Upstroke>2 || k.Downstroke!=Math.Round(k.Downstroke,2) || k.Upstroke!=Math.Round(k.Upstroke,2))
                throw new ArgumentException($"{physical.Code}: RT sensitivities must be 0–2.0 mm in 0.01 mm steps.");
            var down = s.RapidTriggerEnabled && k.Downstroke==0 ? DefaultDownstroke(k.Action_Point) : k.Downstroke;
            var up = s.RapidTriggerEnabled && k.Upstroke==0 ? DefaultUpstroke : k.Upstroke;
            if(s.RapidTriggerEnabled && down>Math.Max(.01m,2m-k.Action_Point))
                throw new ArgumentException($"{physical.Code}: actuation point + downstroke sensitivity must not exceed 2.0 mm (0.01 mm firmware minimum at 2.0 mm AP). Lower actuation or reduce downstroke to {Math.Max(.01m,2m-k.Action_Point):0.00} mm.");
            ds[slot]=(byte)(Math.Max(.01m,down)*100);
            us[slot]=(byte)(Math.Max(.01m,up)*100);
        }
        return new[]{Switch(s.RapidTriggerEnabled)}.Concat(Table(1,ap)).Concat(Table(4,ds)).Concat(Table(5,us)).ToArray();
    }
    internal static byte[] Switch(bool enabled)
    {
        var p=new byte[63]; byte[] header=[0xb5,0,0x1e,1,0,0,1,0,(byte)(enabled?1:0)];header.CopyTo(p,0);return p;
    }
    internal static byte[][] Table(byte command,byte[] values) => Enumerable.Range(0,3).Select(n=>{
        var p=new byte[63];p[0]=0xb6;p[1]=command;p[3]=(byte)n;
        Array.Copy(values,n*59,p,4,Math.Min(59,126-n*59));return p;
    }).ToArray();
    internal static bool IsPlan(byte[][] p)
    {
        if(p.Length!=10 || !(p[0].SequenceEqual(Switch(false)) || p[0].SequenceEqual(Switch(true))))return false;
        for(int n=0;n<9;n++)
        {
            var q=p[n+1];int chunk=n%3,count=chunk==2?8:59;byte sub=(byte)(n<3?1:n<6?4:5);
            if(q.Length!=63 || q[0]!=0xb6 || q[1]!=sub || q[2]!=0 || q[3]!=chunk || q.Skip(4+count).Any(v=>v!=0))return false;
            if(!q.Skip(4).Take(count).All(v=>sub==1?v>=20&&v<=200&&v%10==0:v>=1&&v<=200))return false;
        }
        if(p[0][8]==1)
            for(int slot=0;slot<126;slot++)
                if(p[4+slot/59][4+slot%59]>Math.Max(1,200-p[1+slot/59][4+slot%59]))return false;
        return true;
    }
    internal static byte[] TrackingRequest(bool enabled)
    {
        var p=new byte[63];p[0]=0xb6;p[1]=3;p[2]=(byte)(enabled?1:0);return p;
    }
    // A cycle is three complete, ordered frames, including the HID report ID.
    // The capture establishes byte values, not a calibrated physical distance.
    internal static double[] ParseDepthCycle(IReadOnlyList<byte[]> frames)
    {
        if(frames.Count!=3)throw new ArgumentException("Incomplete depth cycle.");
        var result=new double[126];
        for(int chunk=0;chunk<3;chunk++)
        {
            var f=frames[chunk];int count=chunk==2?8:59;
            if(f.Length!=64 || f[0]!=4 || f[1]!=0xb7 || f[2]!=0 || f[3]!=0 || f[4]!=chunk || f.Skip(5+count).Any(v=>v!=0))
                throw new InvalidOperationException("Unexpected depth frame; tracking stopped.");
            for(int i=0;i<count;i++)result[chunk*59+i]=f[5+i]/100.0;
        }
        return result;
    }
}
