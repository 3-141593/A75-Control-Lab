using HidSharp;
namespace Driver;

// Dedicated guarded original-A75 RGB/remap/performance transport. Advanced pair writes use a separately validated complete plan. Does not enable the general
// HID gate, register a device with KeyboardManager, or accept raw input packets.
public static class A75RgbTrial
{
    public static bool Enabled { get; set; }
    public static bool RemapWritesEnabled => true;
    public static bool PerformanceWritesEnabled => true; // Ordinary RT and AP only.
    public const string RemapLockedMessage = "Remapping requires the guarded hardware trial.";
    public const string PerformanceLockedMessage = "Use the manual saved-profile trial for Last Win or Release Dual Trigger.";
    private static readonly object Sync = new();
    private static bool faulted;
    private static bool trackingActive;
    private static bool advancedActive;
    public static bool AdvancedActive { get { lock(Sync) return advancedActive; } }
    private static readonly A75SectionCache sectionCache = new();
    private static string? cachedPath;
    private static long deviceEpoch, cachedEpoch = -1;
    private static bool watchDevices;
    // Historical transmission result, not a claim about current connection or
    // firmware readback. Covers manual tab applies and automatic profile sync.
    private static string? lastTransmissionSummary;
    public static string? LastTransmissionSummary => Volatile.Read(ref lastTransmissionSummary);

    // Any HID topology change is conservative grounds to discard cached state.
    public static void InvalidateConfigurationCache() => Interlocked.Increment(ref deviceEpoch);
    private static void WatchDevices()
    {
        if (watchDevices) return;
        DeviceList.Local.Changed += (_, _) => InvalidateConfigurationCache();
        watchDevices = true;
    }

    // Exact non-custom combinations observed in the official capture; retained for
    // capture regression checks and diagnostics. Excludes
    // the unexpected multicolour/off action and palette 0 in static mode.
    internal static bool CapturedPreset(int m,int s,int b,int c) =>
        (m==0 && s==5 && b==9 && c==0) ||
        (m==2 && s==5 && b==9 && c>=1 && c<=7) ||
        (m==3 && c==0 && ((s==6 && (b==1 || b==9)) || ((s==0 || s==9) && b==9))) ||
        (m==7 && s==5 && (b==6 || b==9) && c==0) ||
        (m>=1 && m<=18 && m!=2 && m!=3 && m!=7 && s==5 && b==9 && c==0);
    public static A75Draft CapturedSettings(A75Draft d)
    {
        var copy=d.Copy();
        if(copy.Mode<0 || copy.Mode>19) throw new ArgumentException("Unknown lighting mode.");
        copy.Speed=copy.Mode is 3 or 19?6:5;copy.Brightness=9;copy.BrightnessUiLevel=null;
        if(copy.Palette<1 || copy.Palette>7)copy.Palette=1;
        return copy;
    }
    internal static byte[][] Plan(A75Draft d)
    {
        // All bounded, previously unlocked lighting formats are now usable
        // without an unrelated RGB observation. Device identity is checked by Send.
        var packets=d.BuildLighting();
        if(d.Mode==2 && d.Palette==0)throw new InvalidOperationException("Select a named static colour (Red through White). Palette 0 is not approved.");
        return packets;
    }
    public static bool HardwareSessionAvailable
    {
        get { lock(Sync) return Enabled && !A75Safety.DetectEnabled && !A75Safety.LiveEnabled && !faulted; }
    }
    internal static byte[] Frame(byte[] payload)
    {
        if(payload.Length!=63)throw new ArgumentException("Unexpected payload size.");
        var frame=new byte[64];frame[0]=4;payload.CopyTo(frame,1);return frame;
    }
    internal static KeyboardSpecs ParseIdentity(byte[] frame)
    {
        if(frame.Length!=64 || frame[0]!=4 || frame[1]!=0xa0 || frame[2]!=2 || frame[3]!=0 || frame[5]!=0x0b || frame[6]!=4 || frame[7]!=1)
            throw new InvalidOperationException("Unexpected identity response. No lighting writes allowed.");
        return new KeyboardSpecs(frame.Skip(1).ToArray());
    }
    private static void CheckEnabled()
    {
        if(!Enabled || A75Safety.DetectEnabled || A75Safety.LiveEnabled)throw new InvalidOperationException("Start with Run-Hardware-Test.cmd. Normal driver access must be off.");
        if(trackingActive)throw new InvalidOperationException("Stop keystroke tracking and wait for it to finish before applying settings.");
        if(faulted)throw new InvalidOperationException("A previous operation failed. Close the application, check the keyboard with the official driver, and restart only if normal.");
    }
    private static HidDevice Find()
    {
        var all=DeviceList.Local.GetHidDevices().ToArray();
        if(all.Any(A75Safety.MatchesMac))throw new InvalidOperationException("A75-compatible Mac-mode interface detected. Close the app and use the original Fn2 + W to return to Windows mode.");
        var devices=all.Where(A75Safety.Matches).ToArray();
        if(devices.Length!=1)throw new InvalidOperationException($"Expected exactly one matching A75 interface; found {devices.Length}. Check the cable and close other drivers.");
        return devices[0];
    }
    private static KeyboardSpecs Identify(HidStream stream)
    {
        stream.ReadTimeout=1500;stream.WriteTimeout=1500;
        var request=new byte[63];request[0]=0xa0;request[1]=2;
        stream.Write(Frame(request));
        var spec=ParseIdentity(stream.Read());
        DebugLogger.Log($"A75 RGB trial identity: type={spec.KeyboardType} firmware=0x{spec.FirmwareVersionNumeric:X4}");
        return spec;
    }
    public static string Detect()
    {
        lock(Sync)
        {
            CheckEnabled();var device=Find();
            using var gate=DeviceWriteGate.TryAcquire(device.DevicePath,TimeSpan.FromSeconds(1))??throw new InvalidOperationException("Keyboard busy.");
            using var stream=device.Open();var s=Identify(stream);
            return $"Type {s.KeyboardType}; firmware 0x{s.FirmwareVersionNumeric:X4}. "+(A75Safety.ApprovedFirmware(s.KeyboardType,s.FirmwareVersionNumeric)?"Hardware trial eligible.":"Unsupported firmware: all configuration writes blocked.");
        }
    }
    public static bool CanEditRemap(int layer,int slot) => A75CapturedProtocol.CanEditHidSlot(layer,slot);
    internal static byte[][] PlanRemap(A75Draft draft, A75FnPermission permission=A75FnPermission.Disabled)
    {
        foreach(var (id,value) in draft.Remaps)
        {
            if(value is -2 or -3)
            {
                if(!A75FnPermissions.CanAssign(id/128,id%128,value,permission))
                    throw new InvalidOperationException("An additional Fn/Fn2 assignment is blocked by the current permission. Enable the required option or restore the assignment locally. Original special keys and non-Default layers remain protected.");
                continue;
            }
            if(!CanEditRemap(id/128,id%128) || !A75CapturedProtocol.IsSupportedDestination(value))
                throw new ArgumentException($"Protected shortcut or unsupported remap at layer {id/128}, slot {id%128:X2}. Restore that assignment locally before applying.");
        }
        return draft.BuildRemap().Snapshot();
    }
    internal static byte[][] PlanActuation(Profile profile)
    {
        // This trial deliberately sends ONLY the three B6 01 AP reports. No
        // mode flags, RT, pair tables, remapping, calibration, or firmware writes.
        if(profile.Keys_Array is null || profile.Keys_Array.Length!=126)
            throw new ArgumentException("Expected a complete 126-slot performance profile.");
        var settings=profile.Settings;
        if(settings.RapidTriggerEnabled || settings.LastWinEnabled || settings.ReleaseDualTriggerEnabled || settings.RTMatchEnabled || settings.TurboEnabled || settings.KeystrokeTrackingEnabled || settings.LastWinReplaceEnabled || settings.AutoMatchMode!=255)
            throw new InvalidOperationException("Disable advanced modes in the local Performance profile and on the physical keyboard through the official driver before the AP-only trial.");
        var slots=A75VisualLayout.Keys.Select(k=>k.RemapSlot).ToHashSet();
        var bytes=Enumerable.Repeat((byte)200,126).ToArray();
        foreach(int slot in slots)
        {
            var key=profile.Keys_Array[slot] ?? throw new ArgumentException("Missing physical key setting.");
            var ap=key.Action_Point;
            if(ap<0.2m || ap>2m || ap!=Math.Round(ap,1))
                throw new ArgumentException($"Invalid actuation at slot {slot:X2}: {ap}. Expected 0.2–2.0 mm in 0.1 mm steps.");
            if(key.Downstroke!=0 || key.Upstroke!=0)
                throw new InvalidOperationException("AP-only trial requires zero local RT distances. Turn off Rapid Trigger for all keys first.");
            bytes[slot]=(byte)(ap*100);
        }
        return Enumerable.Range(0,3).Select(n=>{
            var p=new byte[63];p[0]=0xb6;p[1]=1;p[3]=(byte)n;
            Array.Copy(bytes,n*59,p,4,Math.Min(59,126-n*59));return p;
        }).ToArray();
    }
    public static void ValidateRemapDraft(A75Draft draft, A75FnPermission permission=A75FnPermission.Disabled) => _=PlanRemap(draft.Copy(),permission);
    public static string ApplyRemap(A75Draft draft, A75FnPermission permission=A75FnPermission.Disabled)
    {
        lock(Sync)
        {
            CheckEnabled();

            if(advancedActive)throw new InvalidOperationException("Apply a complete normal saved profile before editing hardware remaps after an advanced trial.");
            return Send(PlanRemap(draft.Copy(),permission),"Remap");
        }
    }
    public static string ApplyActuation(Profile profile)
    {
        lock(Sync)
        {
            CheckEnabled();

            if(advancedActive)throw new InvalidOperationException("Use Apply saved profile to leave the advanced trial first.");
            return Send(PlanActuation(profile),"Actuation");
        }
    }
    public static string ApplyPerformance(Profile profile)
    {
        lock(Sync)
        {
            CheckEnabled();

            if(advancedActive)throw new InvalidOperationException("Use Apply saved profile to leave the advanced trial first.");
            return Send(A75PerformanceTrial.Plan(profile),"Performance");
        }
    }
    // Full-profile trial: validate every family before opening the device. No
    // advanced mode, legacy remap, or additional Fn override is permitted.
    internal static byte[][] PlanFullProfile(ProfileItem item, bool includeLighting = true)
    {
        var draft=item.A75Draft ?? throw new InvalidOperationException("Save the Remap and Lighting settings in this profile first.");
        var legacy=item.RemapProfile;
        if(legacy is not null && (legacy.PerSlotHidUsage.Any(x=>x!=0) || legacy.LwPairs.Length>0 || legacy.RdtPairs.Length>0 ||
            legacy.KeyCodeDefault.Length>0 || legacy.KeyCodeFn1.Length>0 || legacy.KeyCodeFn2.Length>0 || legacy.HotKeyMap.Count>0))
            throw new InvalidOperationException("This profile contains legacy remaps or pair settings. Use a clean original-A75 profile for the full-profile trial.");
        // Bundled presets use Lw_Temp_list=[[]] even when Last Win is off.
        // Empty groups contain no pair data; retain the guard for nonempty or malformed groups.
        var rtp=item.Profile.RTP;
        if(rtp is not null && (rtp.Rdt_RtpSettings.Length>0 || rtp.Lw_RtpSettings.Length>0 || rtp.Lw_Temp_list.Any(pair => pair is null || pair.Length>0) || rtp.Rdt_Open || rtp.Lw_Open))
            throw new InvalidOperationException("Advanced pair data is not supported in the full-profile trial.");
        var performance=A75PerformanceTrial.Plan(item.Profile);
        var remap=PlanRemap(draft.Copy(), A75FnPermission.Disabled);
        var rgb=includeLighting ? Plan(draft.Copy()) : Array.Empty<byte[]>();
        return performance.Concat(remap).Concat(rgb).ToArray();
    }
    // Diagnostic export only: construct the same payloads as the manual
    // Performance action without opening HID or changing the session cache.
    public static byte[][] PreviewPerformance(ProfileItem item, bool restoreOrdinaryTables = false)
    {
        if(A75AdvancedTrial.Requested(item))return A75AdvancedTrial.Plan(item,includeLighting:false);
        return restoreOrdinaryTables ? PlanFullProfile(item,includeLighting:false) : A75PerformanceTrial.Plan(item.Profile);
    }
    public static int ApplyFullProfile(ProfileItem item, bool includeLighting = true, bool changesOnly = false, bool fastTiming = false)
    {
        lock(Sync)
        {
            CheckEnabled();

            if(A75AdvancedTrial.Requested(item))
            {
                var advanced=A75AdvancedTrial.Plan(item,includeLighting);
                Send(advanced,"Advanced profile",false,out int advancedSent);
                advancedActive=true;
                return advancedSent;
            }
            // Leaving an advanced overlay always restores all ordinary tables.
            // Neither selective skipping nor faster spacing is used on this transition.
            bool selective = UseSelectiveNormalProfile(changesOnly,advancedActive);
            var plan=PlanFullProfile(item, includeLighting);
            Send(plan,"Full profile",selective,out int sent,fastTiming && selective);
            advancedActive=false;
            return sent;
        }
    }
    internal static bool UseSelectiveNormalProfile(bool changesOnly,bool leavingAdvanced) => changesOnly && !leavingAdvanced;
    public static void Track(CancellationToken cancellation, Action<double[]> update)
    {
        lock(Sync)
        {
            CheckEnabled();

            trackingActive=true;
        }
        bool ioStarted=false;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var device=Find();
            using var gate=DeviceWriteGate.TryAcquire(device.DevicePath,TimeSpan.FromSeconds(1))??throw new InvalidOperationException("Keyboard busy.");
            using var stream=device.Open();var spec=Identify(stream);
            if(!A75Safety.ApprovedFirmware(spec.KeyboardType,spec.FirmwareVersionNumeric))throw new InvalidOperationException("Firmware not approved. No tracking requests sent.");
            stream.ReadTimeout=350;stream.WriteTimeout=350;
            try
            {
                while(!cancellation.IsCancellationRequested)
                {
                    if(!A75Safety.Matches(device))throw new InvalidOperationException("Interface changed.");
                    ioStarted=true;
                    stream.Write(Frame(A75PerformanceTrial.TrackingRequest(true)));
                    var frames=new byte[3][];
                    for(int i=0;i<3;i++)frames[i]=stream.Read();
                    var sample=A75PerformanceTrial.ParseDepthCycle(frames);
                    if(!cancellation.IsCancellationRequested)update(sample);
                    if(cancellation.WaitHandle.WaitOne(20))break;
                }
            }
            finally
            {
                // One explicit stop, no retries. A failing stop faults the session.
                if(ioStarted && A75Safety.Matches(device))stream.Write(Frame(A75PerformanceTrial.TrackingRequest(false)));
            }
        }
        catch(OperationCanceledException) when(cancellation.IsCancellationRequested && !ioStarted) { }
        catch(Exception)
        {
            if(ioStarted)lock(Sync){faulted=true;sectionCache.Clear();InvalidateConfigurationCache();}
            throw;
        }
        finally { lock(Sync)trackingActive=false; }
    }
    // Full AP table: 59 + 59 + 8 bytes. No other B6 subcommands permitted.
    internal static bool IsActuationPlan(byte[][] plan) => plan.Length==3 && plan.Select((p,i)=>
        p.Length==63 && p[0]==0xb6 && p[1]==1 && p[2]==0 && p[3]==i &&
        p.Skip(4).Take(i==2?8:59).All(v=>v>=20 && v<=200 && v%10==0) &&
        (i!=2 || p.Skip(12).All(v=>v==0))).All(ok=>ok);
    public static string Apply(A75Draft draft)
    {
        lock(Sync)
        {
            CheckEnabled();return Send(Plan(draft.Copy()),"RGB");
        }
    }
    private static bool IsRgbPlan(byte[][] plan) => (plan.Length is 1 or 7) && plan.All(p=>p.Length==63 && p[0]==0xae && p[1]==1);
    private static bool IsRemapPlan(byte[][] plan) => plan.Length==42 && plan.Select((p,i)=>p.Length==63 && p[0]==0xa0 && p[1]==2 && p[2]==4 && p[3]==i%14+1 && p[4]==14 && p[5]==i/14+1 && p[60]==0xa5 && p[61]==0 && p[62]==0).All(x=>x);
    internal static bool IsFullProfilePlan(byte[][] plan) => (plan.Length is 52 or 53 or 59) &&
        A75PerformanceTrial.IsPlan(plan[..10]) && IsRemapPlan(plan[10..52]) && (plan.Length==52 || IsRgbPlan(plan[52..]));
    // sent is the 1-based index of the report just transmitted. The full
    // remap compatibility sequence is always 10 performance + 42 remap + RGB.
    internal static int ProfilePacketDelayMs(bool combined,bool fast,int sent,int count)
    {
        if(!combined)return 15;
        if(!fast)return 30;
        // B5 switch, each B6 table, each complete remap layer, and final report.
        return sent==count || sent is 1 or 4 or 7 or 10 or 24 or 38 or 52 ? 30 : 15;
    }
    // Private transport accepts only plans produced by the semantic builders.
    private static string Send(byte[][] plan,string family) => Send(plan,family,false,out _);
    private static string Send(byte[][] plan,string family,bool changesOnly,out int sent,bool fastTiming=false)
    {
        sent=0;
        bool valid=family switch {
            "RGB" => IsRgbPlan(plan),
            "Remap" => IsRemapPlan(plan),
            "Actuation" => IsActuationPlan(plan),
            "Performance" => A75PerformanceTrial.IsPlan(plan),
            "Full profile" => IsFullProfilePlan(plan),
            "Advanced profile" => A75AdvancedTrial.IsPlan(plan),
            _ => false
        };
        if(!valid)throw new InvalidOperationException("Only validated RGB, guarded remap, ordinary performance and advanced-profile plans may reach the transport.");
        WatchDevices();
        try
        {
            var device=Find();
            using var gate=DeviceWriteGate.TryAcquire(device.DevicePath,TimeSpan.FromSeconds(1))??throw new InvalidOperationException("Keyboard busy.");
            using var stream=device.Open();var spec=Identify(stream);
            if(!A75Safety.ApprovedFirmware(spec.KeyboardType,spec.FirmwareVersionNumeric))throw new InvalidOperationException("Firmware not approved. No configuration sent.");
            long epoch=Interlocked.Read(ref deviceEpoch);
            if(cachedEpoch!=epoch || cachedPath!=device.DevicePath)
            {
                sectionCache.Clear();cachedPath=device.DevicePath;cachedEpoch=epoch;
            }
            var sections=family=="Full profile" ? sectionCache.Select(plan,changesOnly) :
                family switch {
                    "RGB" => new[]{(A75Section.Lighting,plan)},
                    "Remap" => new[]{(A75Section.Remap,plan)},
                    "Performance" => new[]{(A75Section.Performance,plan)},
                    _ => Array.Empty<(A75Section,byte[][])>()
                };
            var wire=family is "Actuation" or "Advanced profile" ? plan : sections.SelectMany(s=>s.Item2).ToArray();
            // Reproduce the slower, successful manual full-profile cadence
            // when a remap table is included. Keep the fast lighting-only path.
            bool combined = family == "Advanced profile" || (family == "Full profile" && sections.Any(s => s.Item1 == A75Section.Remap));
            // Faster timing is an explicit, session-only automatic-sync experiment.
            // Preserve the complete validated plan, the identity gate and the
            // 30 ms pauses after table/layer boundaries and at completion.
            DebugLogger.Log($"A75 {family}: {wire.Length}/{plan.Length} configuration reports selected; sections={string.Join(",", sections.Select(s => s.Item1))}; timing={(combined ? (fastTiming ? "fast 15/30ms" : "safe 30ms") : "15ms")}; changesOnly={changesOnly}.");
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            foreach(var packet in wire)
            {
                if(!A75Safety.Matches(device) || Interlocked.Read(ref deviceEpoch)!=epoch)throw new InvalidOperationException("Interface or device list changed.");
                stream.Write(Frame(packet));sent++;
                DebugLogger.Log($"A75 {family} trial sent {sent}/{wire.Length}: {Convert.ToHexString(packet)}");
                Thread.Sleep(ProfilePacketDelayMs(combined,fastTiming,sent,wire.Length));
            }
            if (Interlocked.Read(ref deviceEpoch)!=epoch)
                throw new InvalidOperationException("Device list changed during transmission.");
            if(family=="Advanced profile")sectionCache.Clear();
            else if(family=="Actuation")sectionCache.Forget(A75Section.Performance);
            else foreach(var section in sections)sectionCache.Remember(section.Item1,section.Item2);
            DebugLogger.Log($"A75 {family}: completed {sent} configuration reports in {elapsed.ElapsedMilliseconds} ms (after identity; no firmware readback).");
            Volatile.Write(ref lastTransmissionSummary,
                $"{DateTime.Now:HH:mm:ss} {family}: {sent}/{wire.Length} configuration reports sent; firmware identity approved (0x{spec.FirmwareVersionNumeric:X4}); no firmware readback.");
            return $"Sent {sent}/{wire.Length} {family} reports. Check physical behaviour and typing. No firmware readback verification.";
        }
        catch(Exception ex)
        {
            Volatile.Write(ref lastTransmissionSummary,
                $"{DateTime.Now:HH:mm:ss} {family}: failed after {sent} configuration reports; delivery may be incomplete.");
            faulted=true;sectionCache.Clear();InvalidateConfigurationCache();DebugLogger.Log($"A75 {family} trial stopped after {sent}/{plan.Length} writes: {ex.GetType().Name}: {ex.Message}");
            throw new InvalidOperationException($"Stopped after {sent}/{plan.Length} {family} reports. Delivery may be incomplete. No retry. Close the app and check normal keyboard operation. {ex.Message}",ex);
        }
    }
}
