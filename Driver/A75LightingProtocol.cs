namespace Driver;

// Captured A75 0x0027 LED table order; pure builder, no transport.
public static class A75LightingProtocol
{
    private static readonly byte[][] Groups =
    [
        [0x80, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C, 0x8D],
        [0x8E, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0x9B, 0x9C, 0x9D, 0x9E, 0x9F, 0xA0],
        [0xA1, 0xA2, 0xA4, 0xAA, 0xAB, 0xAC, 0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3],
        [0xB4, 0xB5, 0xB6, 0xB7, 0xB9, 0xBF, 0xC0, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6],
        [0xC7, 0xC8, 0xC9, 0xCA, 0xCC, 0xCE, 0xD4, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA, 0xDB],
        [0xDC, 0xDD, 0xDE, 0xDF, 0xE1, 0xE2, 0xE3, 0xE9, 0xEA, 0xEB, 0xEF, 0xF3, 0xF4],
        [0xF5, 0xF7, 0xF8, 0xF9],
    ];
    public static int[] Slots() => Groups.SelectMany(g=>g).Select(a=>(int)a-128).ToArray();
    public static byte[][] Custom(IReadOnlyDictionary<int,int> colors, int brightness=9)
    {
        if (brightness < 1 || brightness > 9) throw new ArgumentOutOfRangeException(nameof(brightness));
        var allowed=Slots().ToHashSet();
        if (colors.Any(kv=>!allowed.Contains(kv.Key) || kv.Value < 0 || kv.Value > 0xffffff))
            throw new ArgumentException("Invalid LED slot or RGB value");
        return Groups.Select(group=>{
            var p=new byte[63]; p[0]=0xae; p[1]=1; p[4]=0x13; p[5]=6; p[6]=(byte)brightness; p[7]=0xff;
            int off=8;
            foreach(byte a in group){int rgb=colors.TryGetValue(a-128,out int v)?v:0; p[off++]=a; p[off++]=(byte)(rgb>>16); p[off++]=(byte)(rgb>>8); p[off++]=(byte)rgb;}
            p[off]=0xff; return p;
        }).ToArray();
    }
}

// Semantic profile data, not arbitrary raw packets. Missing edits preserve the
// captured remap baseline. New custom-light drafts start with black LEDs.
public static class A75SliderScale
{
    // Display levels 5 and 6 both map to hardware level 5. No zero or 10 is sent.
    public static int BrightnessToWire(int level) => level is >=1 and <=10
        ? 1 + ((level-1)*8+4)/9 : throw new ArgumentOutOfRangeException(nameof(level));
    public static int BrightnessToDisplay(int wire) => wire is >=1 and <=9
        ? Enumerable.Range(1,10).First(level=>BrightnessToWire(level)==wire)
        : throw new ArgumentOutOfRangeException(nameof(wire));
    public static int SpeedToWire(int level) => level is >=1 and <=10
        ? level-1 : throw new ArgumentOutOfRangeException(nameof(level));
    public static int SpeedToDisplay(int wire) => wire is >=0 and <=9
        ? wire+1 : throw new ArgumentOutOfRangeException(nameof(wire));
}

public sealed record A75Draft
{
    public int Mode { get; set; } = 3;
    public int Speed { get; set; } = 6;
    public int Brightness { get; set; } = 9;
    // Optional display preference preserves the choice of the two equivalent middle levels.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? BrightnessUiLevel { get; set; }
    public int DisplayBrightness() => BrightnessUiLevel is int level && level is >=1 and <=10 && A75SliderScale.BrightnessToWire(level)==Brightness
        ? level : A75SliderScale.BrightnessToDisplay(Brightness);
    public void SetDisplayBrightness(int level){Brightness=A75SliderScale.BrightnessToWire(level);BrightnessUiLevel=level;}
    public int Palette { get; set; } = 1;
    public Dictionary<int,int> Remaps { get; set; } = new(); // key = layer*128 + slot; -2 Fn, -3 Fn2
    public Dictionary<int,int> Colors { get; set; } = new();
    public Dictionary<int,A75MacroBinding> MacroBindings { get; set; } = new();
    // Keep legacy drafts readable and reversible; do not silently mutate saved profiles.
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasAdditionalFnAssignments => Remaps.Values.Any(v=>v is -2 or -3);
    public int RemoveAdditionalFnAssignments()
    {
        var keys=Remaps.Where(kv=>kv.Value is -2 or -3).Select(kv=>kv.Key).ToArray();
        foreach(int key in keys) Remaps.Remove(key);
        return keys.Length;
    }
    public A75CapturedProtocol BuildRemap()
    {
        A75MacroAssignments.Validate(this);
        var p = new A75CapturedProtocol();
        foreach(var (key,value) in Remaps)
        {
            int layer=key/128, slot=key%128;
            if(layer<1 || layer>3 || !A75CapturedProtocol.CanEditHidSlot(layer,slot)) throw new ArgumentException("Invalid remap slot");
            if(value is -2 or -3){if(layer!=1)throw new ArgumentException("Fn assignment must use default layer");p.AssignAdditionalFn(slot,value==-3);}
            else if(A75CapturedProtocol.IsSupportedMediaUsage(value))p.AssignMedia(layer,slot,value);
            else {if(!A75CapturedProtocol.IsSupportedHidUsage(value))throw new ArgumentException("Invalid HID usage");p.AssignHid(layer,slot,(byte)value);}
        }
        return p;
    }
    // Off and static do not have an adjustable animation speed. Preserve the
    // user's slider preferences in the draft, but use captured fixed values on
    // the wire. Custom light still uses the original captured 6/9 format.
    public int EffectiveSpeed() => Mode switch { 0 or 2 => 5, 19 => 6, _ => Speed };
    public int EffectiveBrightness() => Mode is 0 or 19 ? 9 : Brightness;
    public byte[][] BuildLighting()
    {
        if(Speed<0 || Speed>9 || Brightness<1 || Brightness>9 || Palette<0 || Palette>7)throw new ArgumentException("Invalid lighting setting");
        return Mode==19 ? A75LightingProtocol.Custom(Colors) : [A75CapturedProtocol.Lighting(Mode,EffectiveSpeed(),EffectiveBrightness(),Mode==2?Palette:0)];
    }
    public A75Draft Copy() => this with { Remaps=new(Remaps),Colors=new(Colors),MacroBindings=MacroBindings.ToDictionary(kv=>kv.Key,kv=>kv.Value with { }) };
}
