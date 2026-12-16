namespace Driver;

// Visual simulation calibrated against recordings of the original A75 at
// speeds 1, 6 and 10. Timings are estimates, not firmware constants.
// This code is intentionally separate from USB reports and saved settings.
public static class A75LightingPreview
{
    private static readonly int[] Palette = [0x999999,0xff0000,0x00ff00,0x0000ff,0xffff00,0xff00ff,0x00ffff,0xffffff];
    private static readonly A75VisualKey FountainOrigin = A75VisualLayout.Keys.First(k=>k.Code=="u");
    public static int PaletteRgb(int index) => Palette[Math.Clamp(index,0,7)];
    public static bool IsAnimated(int mode) => mode is 1 or >=3 and <=18;

    // Seconds per pattern cycle. Speed 6 is wire value 5. The middle anchor
    // avoids treating the speed slider as a linear frequency multiplier.
    public static double CyclesPerSecond(int mode,int speed)
    {
        (double slow,double middle,double fast)=mode switch
        {
            1 => (3.7,2.2,.93),
            3 => (65,38,10),
            4 => (4,2.4,1.3),
            5 => (3,2.2,1.2),
            6 => (4,3.2,1.4),
            7 => (8.5,3.2,2.27),
            8 => (3.5,2.9,.8),
            9 => (2.9,1.6,.8),
            10 => (4,2.8,1.4),
            11 => (14,9,5),
            12 => (1.9,1.1,.47),
            13 => (13,9,4),
            14 => (34,23,10),
            15 => (9,5.5,1.5),
            16 => (4,2.2,1.1),
            17 => (3,1.35,.55), // complete reactive burst, not time between user presses
            18 => (4,2.0,.87),
            _ => (1,1,1)
        };
        if(!IsAnimated(mode))return 0;
        int v=Math.Clamp(speed,0,9);
        // These two modes use measured timing directly. Other previews retain
        // the user's requested slight slowdown.
        double rateScale=mode is 7 or 17?1:.85;
        return rateScale/(v<=5?slow+(middle-slow)*v/5.0:middle+(fast-middle)*(v-5)/4.0);
    }

    private static readonly int[] SnakeRoute=BuildSnakeRoute();
    private static int[] BuildSnakeRoute()
    {
        var keys=A75VisualLayout.Keys;
        var route=new List<A75VisualKey>{keys[0]};
        for(int step=1;step<1024;step++)
        {
            var last=route[^1];
            var recent=route.TakeLast(8).Select(k=>k.LedSlot).ToHashSet();
            var candidates=keys.Where(k=>!recent.Contains(k.LedSlot)).ToArray();
            // Restrict each move to the nearest available physical neighbours.
            double Distance(A75VisualKey k)=>Math.Pow(k.X+k.Width/2-last.X-last.Width/2,2)
                +Math.Pow(k.Row-last.Row,2);
            double nearest=candidates.Min(Distance);
            var neighbours=candidates.Where(k=>Distance(k)<=nearest+.65).ToArray();
            route.Add(neighbours[(int)(Hash(step,17)*neighbours.Length)]);
        }
        // Ping-pong at the ends rather than jumping across the keyboard.
        return route.Concat(route.Skip(1).SkipLast(1).Reverse()).Select(k=>k.LedSlot).ToArray();
    }

    private static double Frac(double x) => x-Math.Floor(x);
    private static double Pulse(double distance,double width) => Math.Clamp(1-Math.Abs(distance)/width,0,1);
    private static double Clamp(double x) => Math.Clamp(x,0,1);
    private static double Hash(int slot,int cycle) => Frac(Math.Sin(slot*12.9898+cycle*78.233)*43758.5453);
    private static double Ease(double x){x=Clamp(x);return x*x*(3-2*x);}
    private static int Scale(int rgb,double level)
    {
        level=Clamp(level);
        return ((int)Math.Round(((rgb>>16)&255)*level)<<16)
            | ((int)Math.Round(((rgb>>8)&255)*level)<<8)
            | (int)Math.Round((rgb&255)*level);
    }
    private static int Hue(double h)
    {
        double f=Frac(h)*6;int sector=(int)f;int v=(int)Math.Round((f-sector)*255);
        return sector switch {0=>0xff0000|(v<<8),1=>((255-v)<<16)|0xff00,2=>0xff00|v,
            3=>((255-v)<<8)|0xff,4=>(v<<16)|0xff,_=>0xff0000|(255-v)};
    }

    // Phase advances continuously at the selected effect's rate. Simulated
    // presses are used for reactive modes; no input is captured or injected.
    public static int Sample(A75Draft draft,A75VisualKey key,double phase)
    {
        if(draft.Mode==0)return 0;
        if(draft.Mode==19)return Scale(draft.Colors.GetValueOrDefault(key.LedSlot),.88);
        double brightness=Math.Clamp(draft.Brightness,1,9)/9.0;
        if(draft.Mode==2)return Scale(PaletteRgb(draft.Palette),brightness*.88);
        if(!IsAnimated(draft.Mode))return 0;
        double x=(key.X+key.Width/2)/A75VisualLayout.Width,y=(key.Row+.5)/6.0;
        double dx=x-.5,dy=y-.5;
        double p=Frac(phase);int cycle=(int)Math.Floor(phase);
        int rgb=Hue(phase);double level=1;
        switch(draft.Mode)
        {
            case 1: // Curved rainbow arms spiral around the centre
                double spiralRadius=Math.Sqrt(dx*dx+dy*dy*.14);
                double spiralAngle=Math.Atan2(dy*.38,dx)/(2*Math.PI);
                rgb=Hue(spiralAngle+spiralRadius*1.35-phase);break;
            case 3: // Spectrum: whole board changes hue slowly
                break;
            case 4: // Breath: hue stays fixed throughout each fade
                rgb=Hue(cycle/3.0);level=Math.Pow(Math.Sin(Math.PI*p),2);break;
            case 5: // Light by press: one stable colour per simulated hit
                var hit=A75VisualLayout.Keys[(int)(Hash(7,cycle)*A75VisualLayout.Keys.Count)];
                rgb=Hue(cycle/6.0);level=key.LedSlot==hit.LedSlot?Math.Pow(1-p,1.4):0;break;
            case 6: // Stars: independent colour changes, no forced black gap
                double starPhase=phase+Hash(key.LedSlot,0)*4;
                int starCycle=(int)Math.Floor(starPhase);
                double t=Frac(starPhase);
                double from=Hash(key.LedSlot,starCycle),to=Hash(key.LedSlot,starCycle+1);
                double change=Frac(to-from+.5)-.5;
                rgb=Hue(from+change*Ease(t));
                level=.72+.28*Math.Pow(Math.Sin(Math.PI*t),2);break;
            case 7: // A rainbow band reflects diagonally off the top and bottom
                double zig=Frac(x*.62-phase);
                double waveRow=1-Math.Abs(zig*2-1);
                rgb=Hue(x*.62-phase);
                level=Ease(Pulse(y-waveRow,.26));break;
            case 8: // Center Surfing: mirrored bands travel toward the centre
                double outward=Math.Abs(dx)*2;
                rgb=Hue(outward*.76+phase);break;
            case 9: // Surfing down: broad horizontal rainbow bands
                rgb=Hue(y*.83-phase);break;
            case 10: // Ripple: broad rings with a stable colour per hit
                double cx=.2+.6*Hash(11,cycle),cy=.2+.6*Hash(23,cycle);
                double distance=Math.Sqrt((x-cx)*(x-cx)+.16*(y-cy)*(y-cy));
                rgb=Hue(cycle/6.0+distance*.45);level=Pulse(distance-p*.85,.15)*Ease((1-p)*2);break;
            case 11: // Three two-row lanes; the middle travels the other way
                int fishLane=key.Row/2;
                double fishDirection=fishLane==1?1-x:x;
                double fishHead=-.25+1.5*p;
                double fishTail=fishHead-fishDirection;
                rgb=Hue(fishTail/.40+cycle/12.0);
                level=fishTail>=0&&fishTail<=.40
                    ?Ease(Math.Min(fishTail+.02,.40-fishTail)*22):0;break;
            case 12: // Colorful Fountain: concentric colours centred on U
                double ux=(FountainOrigin.X+FountainOrigin.Width/2)/A75VisualLayout.Width;
                double uy=(FountainOrigin.Row+.5)/6.0;
                double radius=Math.Sqrt(Math.Pow(x-ux,2)+Math.Pow((y-uy)*6/A75VisualLayout.Width,2));
                rgb=Hue(radius*1.8-phase);break;
            case 13: // Traffic: narrow rainbow runners on independently offset rows
                double lane=key.Row%2==0?x:1-x;
                double car=Frac(lane-p+key.Row*.23);
                rgb=Hue(car/.32+key.Row*.14+cycle/12.0);
                level=car<.32?Ease(Math.Min(car,.32-car)*35):0;break;
            case 14: // Constant-length snake follows a repeatable wandering route
                int snakeStep=(int)Math.Floor(phase*90);
                level=0;
                var body=new HashSet<int>();
                for(int offset=0;body.Count<8&&offset<32;offset++)
                {
                    int index=((snakeStep+8-offset)%SnakeRoute.Length+SnakeRoute.Length)%SnakeRoute.Length;
                    int slot=SnakeRoute[index];
                    if(!body.Add(slot))continue;
                    if(slot==key.LedSlot){rgb=Hue((body.Count-1)/8.0);level=1;break;}
                }
                break;
            case 15: // Repeat Surfing: one rainbow sweep at a time, alternating directions
                double sweep=cycle%2==0?x:1-x;
                double front=-.22+1.44*p;
                double band=front-sweep;
                rgb=Hue(band/.46);
                level=band>=0&&band<=.46?Ease(Math.Min(band+.015,.46-band)*22):0;break;
            case 16: // Top half moves right, bottom half moves left
                double cross=key.Row<3?x:1-x;
                rgb=Hue(cross-phase);break;
            case 17: // Laser Key: directional rainbow streak from a simulated press
                var laserKey=A75VisualLayout.Keys[(int)(Hash(19,cycle)*A75VisualLayout.Keys.Count)];
                double lx=(laserKey.X+laserKey.Width/2)/A75VisualLayout.Width;
                double beam=Math.Abs(x-lx);
                // Reach the farther end before fading; nearby keys retain a
                // broad coloured trail while the two fronts expand along the row.
                var rowKeys=A75VisualLayout.Keys.Where(k=>k.Row==laserKey.Row);
                double reach=rowKeys.Max(k=>Math.Abs((k.X+k.Width/2)/A75VisualLayout.Width-lx));
                double beamFront=reach*Math.Min(1,p/.76);
                double trail=beamFront-beam;
                rgb=Hue(Hash(41,cycle)+beam*.8);
                level=key.Row==laserKey.Row&&beam<=beamFront&&p<.98
                    ?Ease((reach+.12-trail)*8)*Ease((.98-p)/.16):0;break;
            case 18: // Random Fountain: local bursts of colour, not flickering hues
                double fx=Hash(31,cycle),fy=Hash(37,cycle);
                double spread=Math.Sqrt((x-fx)*(x-fx)+.16*(y-fy)*(y-fy));
                rgb=Hue(Hash(41,cycle)+spread*.8);level=Pulse(spread-p*.8,.16)*Ease((1-p)*2);break;
        }
        return Scale(rgb,brightness*level*.88);
    }
}
