using Driver;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
namespace WpfApp.Macros;

// Explicit recording only. A single low-level hook ignores injected input;
// playback is serialized and always releases keys it pressed on cancellation.
internal sealed class A75MacroRuntime : IDisposable
{
    internal static A75MacroRuntime? Current { get; private set; }
    private readonly Dispatcher dispatcher;
    private readonly HookProc hookProc;
    private IntPtr hook;
    private Dictionary<int,string> bindings=new();
    private A75Draft? appliedDraft;
    private readonly HashSet<int> triggerHeld=new();
    private readonly HashSet<int> swallowUps=new();
    private readonly HashSet<(int,bool)> recordedHeld=new();
    private readonly List<A75MacroStep> recorded=new();
    private readonly Stopwatch clock=new();
    private long previousMs;
    private CancellationTokenSource? playback;
    private Task? playbackTask;
    private int activeTrigger;
    private A75MacroPlayback activeMode;
    internal bool Recording { get; private set; }
    internal Func<bool>? EditorOpen { get; set; }
    internal event Action? RecordingStopped;
    internal event Action<string>? Error;
    internal A75MacroRuntime(Dispatcher dispatcher)
    {this.dispatcher=dispatcher;hookProc=OnKey;Current=this;}
    private void EnsureHook()
    {
        if(hook!=IntPtr.Zero)return;
        hook=SetWindowsHookEx(13,hookProc,GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Could not start the macro keyboard listener.");
    }
    internal void Activate(A75Draft draft)
    {
        Stop();
        var next=draft.MacroBindings.Values.ToDictionary(b=>0x7c+b.TriggerUsage-0x68,b=>b.MacroId);
        if(next.Count>0){_=A75MacroStore.All;EnsureHook();}
        bindings=next;appliedDraft=draft.Copy();
    }
    internal void StartRecording()
    {
        Stop();EnsureHook();recorded.Clear();recordedHeld.Clear();previousMs=0;clock.Restart();Recording=true;
    }
    internal List<A75MacroStep> EndRecording()
    {
        if(Recording)
        {
            Recording=false;clock.Stop();
            foreach(var (key,extended) in recordedHeld)recorded.Add(new(){Key=key,Extended=extended,Down=false});
            recordedHeld.Clear();RecordingStopped?.Invoke();
        }
        return recorded.Select(s=>s.Copy()).ToList();
    }
    private IntPtr OnKey(int code,IntPtr message,IntPtr pointer)
    {
        if(code<0)return CallNextHookEx(hook,code,message,pointer);
        try
        {
            var data=Marshal.PtrToStructure<KeyData>(pointer);
            if((data.Flags&0x12)!=0)return CallNextHookEx(hook,code,message,pointer);
            int key=(int)data.Vk;bool down=message==(IntPtr)0x100||message==(IntPtr)0x104;
            bool up=message==(IntPtr)0x101||message==(IntPtr)0x105;
            if(!down&&!up)return CallNextHookEx(hook,code,message,pointer);
            if(key==0x7b)
            {
                if(down){Stop();if(Recording)EndRecording();}
                return CallNextHookEx(hook,code,message,pointer);
            }
            if(Recording)
            {
                var identity=(key,(data.Flags&1)!=0);
                bool changed=down?recordedHeld.Add(identity):recordedHeld.Remove(identity);
                if(changed)
                {
                    long now=clock.ElapsedMilliseconds;
                    recorded.Add(new(){Key=key,Extended=identity.Item2,Down=down,DelayMs=recorded.Count==0?0:(int)Math.Min(600000,now-previousMs)});previousMs=now;
                    if(recorded.Count>=1700||now>=600000)EndRecording();
                }
                return CallNextHookEx(hook,code,message,pointer);
            }
            // Consume the release of an intercepted press even across profile changes.
            if(up&&swallowUps.Remove(key))
            {
                triggerHeld.Remove(key);
                if(key==activeTrigger&&activeMode==A75MacroPlayback.RepeatWhileHeld)Stop();
                return (IntPtr)1;
            }
            if(!bindings.TryGetValue(key,out string? id))return CallNextHookEx(hook,code,message,pointer);
            if(down)
            {
                swallowUps.Add(key);
                if(triggerHeld.Add(key) && EditorOpen?.Invoke()!=true)
                {
                    if(playbackTask?.IsCompleted==false)
                    {if(activeMode==A75MacroPlayback.Toggle&&activeTrigger==key)Stop();}
                    else if(A75MacroStore.Find(id) is { } macro)StartPlayback(macro,key);
                }
            }
            return (IntPtr)1;
        }
        catch(Exception ex){dispatcher.BeginInvoke(()=>Error?.Invoke("Macro input: "+ex.Message));return CallNextHookEx(hook,code,message,pointer);}
    }
    private void StartPlayback(A75Macro macro,int trigger)
    {
        macro=macro.Copy();macro.Validate();
        activeMode=macro.Playback;activeTrigger=trigger;playback=new();var token=playback.Token;
        playbackTask=Task.Run(async()=>
        {
            var held=new HashSet<(int,bool)>();
            try
            {
                do
                {
                    bool first=true;
                    foreach(var step in macro.Steps)
                    {
                        token.ThrowIfCancellationRequested();
                        if((!first||macro.IncludeInitialDelay)&&step.DelayMs>0)await Task.Delay(step.DelayMs,token);
                        first=false;
                        Send(step.Key,step.Extended,step.Down);
                        if(step.Down)held.Add((step.Key,step.Extended));else held.Remove((step.Key,step.Extended));
                    }
                    if(macro.Playback==A75MacroPlayback.Once)break;
                    await Task.Delay(10,token); // avoid a zero-delay repeat spinning
                }while(!token.IsCancellationRequested);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){_=dispatcher.BeginInvoke(()=>Error?.Invoke("Macro playback: "+ex.Message));}
            finally{foreach(var (key,extended) in held){try{Send(key,extended,false);}catch(Exception ex){DebugLogger.Log("Macro release: "+ex.Message);}}}
        });
    }
    internal void Stop(){playback?.Cancel();}
    internal void Deactivate(){Stop();bindings=new();appliedDraft=null;}
    internal void RestoreDeletedMacro(string id)
    {
        if(appliedDraft is null)return;
        var restored=appliedDraft.Copy();
        var affected=restored.MacroBindings.Where(kv=>kv.Value.MacroId==id).Select(kv=>kv.Key).ToArray();
        if(affected.Length==0)return;
        Stop();foreach(int key in affected)A75MacroAssignments.Remove(restored,key);
        try{A75RgbTrial.ApplyRemap(restored);Activate(restored);}
        catch{Deactivate();throw;}
    }
    public void Dispose()
    {
        Stop();EndRecording();
        // Shutdown must finish releasing injected modifiers before the process exits.
        try{playbackTask?.Wait(TimeSpan.FromSeconds(1));}catch(AggregateException){}
        if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
        Current=null;
    }
    private static void Send(int key,bool extended,bool down)
    {
        extended=extended || key is >=0x21 and <=0x28 or 0x2d or 0x2e or 0x5b or 0x5c or 0x5d or 0x6f or 0x90 or 0xa3 or 0xa5;
        var input=new Input{Type=1,Data=new Union{Keyboard=new KeyboardInput{Vk=(ushort)key,Flags=(extended?1u:0u)|(down?0u:2u)}}};
        if(SendInput(1,new[]{input},Marshal.SizeOf<Input>())!=1)throw new InvalidOperationException("Windows rejected macro input. An elevated application may require matching permissions.");
    }
    [StructLayout(LayoutKind.Sequential)] private struct KeyData{public uint Vk,Scan,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput{public ushort Vk,Scan;public uint Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput{public int X,Y;public uint Data,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)] private struct Union{[FieldOffset(0)]public KeyboardInput Keyboard;[FieldOffset(0)]public MouseInput Mouse;}
    [StructLayout(LayoutKind.Sequential)] private struct Input{public uint Type;public Union Data;}
    private delegate IntPtr HookProc(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)]private static extern IntPtr SetWindowsHookEx(int id,HookProc callback,IntPtr module,uint thread);
    [DllImport("user32.dll")]private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]private static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,Input[] inputs,int size);
}
