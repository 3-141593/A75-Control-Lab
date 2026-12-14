using Driver;
using Xunit;
using System.Text.Json;
namespace DrunkDeer.Tests;
public sealed class A75RgbTrialTests
{
    [Fact] public void PresetAllowlistMatchesCaptureExactlyExceptExcludedActions()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"A75RgbCaptureFixtures.json")));
        var observed=new HashSet<string>();
        foreach(var e in doc.RootElement.EnumerateArray())
        {
            var p=Convert.FromHexString(e.GetProperty("reports")[0].GetString()!);
            if(p[4]==19 || (p[4]==0 && p[5]==0) || (p[4]==2 && p[7]==0))continue;
            observed.Add(Convert.ToHexString(p));
        }
        var allowed=new HashSet<string>();
        for(int m=0;m<19;m++)for(int s=0;s<10;s++)for(int b=1;b<=9;b++)for(int c=0;c<8;c++)
            if(A75RgbTrial.CapturedPreset(m,s,b,c))allowed.Add(Convert.ToHexString(A75CapturedProtocol.Lighting(m,s,b,c)));
        Assert.True(observed.SetEquals(allowed));
    }
    [Fact] public void CustomNeedsNoPriorLightingAndUsesOnlySevenRgbReports()
    {
        var d=new A75Draft{Mode=19};d.Colors[43]=0xff0000;
        var packets=A75RgbTrial.Plan(d);Assert.Equal(7,packets.Length);
        Assert.All(packets,p=>{Assert.Equal(63,p.Length);Assert.Equal((byte)0xae,p[0]);Assert.Equal((byte)19,p[4]);Assert.Equal((byte)4,A75RgbTrial.Frame(p)[0]);});
        d.Colors[1]=0xff;Assert.Throws<ArgumentException>(()=>A75RgbTrial.Plan(d));
        Assert.Single(A75RgbTrial.Plan(new A75Draft{Mode=3,Speed=4,Brightness=4}));
        Assert.False(A75Safety.LiveEnabled);
    }
    [Fact] public void BoundedIndependentSliderValuesNeedNoPriorLighting()
    {
        for(int m=1;m<=18;m++)for(int speed=0;speed<=9;speed++)for(int brightness=1;brightness<=9;brightness++)
        {
            var d=new A75Draft{Mode=m,Speed=speed,Brightness=brightness,Palette=4};
            var p=Assert.Single(A75RgbTrial.Plan(d));
            Assert.Equal(63,p.Length);
            Assert.Equal(new byte[]{0xae,1,0,0,(byte)m,(byte)(m==2?5:speed),(byte)brightness,(byte)(m==2?4:0)},p[..8]);
            Assert.All(p[8..],v=>Assert.Equal((byte)0,v));
            Assert.Equal(d.BuildLighting()[0],p);
            Assert.Equal(speed,d.Speed);Assert.Equal(brightness,d.Brightness);
        }
    }
    [Fact] public void InvalidValuesRemainBlockedAndOffAndCustomStayCanonical()
    {
        var d=new A75Draft{Mode=0,Speed=0,Brightness=1};
        Assert.Equal(new byte[]{0xae,1,0,0,0,5,9,0},Assert.Single(A75RgbTrial.Plan(d))[..8]);
        d.Mode=19;var custom=A75RgbTrial.Plan(d);Assert.Equal(7,custom.Length);
        Assert.All(custom,p=>Assert.Equal(new byte[]{0xae,1,0,0,19,6,9,255},p[..8]));
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.Plan(new A75Draft{Speed=-1}));
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.Plan(new A75Draft{Speed=10}));
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.Plan(new A75Draft{Brightness=0}));
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.Plan(new A75Draft{Brightness=10}));
        Assert.Throws<ArgumentOutOfRangeException>(()=>A75RgbTrial.Plan(new A75Draft{Mode=20}));
        Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.Plan(new A75Draft{Mode=2,Palette=0}));
    }
    [Fact] public void IdentityAndReportFramingFailClosed()
    {
        var p=new byte[63];Convert.FromHexString("A00200010B04012700001E2B560001").CopyTo(p,0);
        var frame=A75RgbTrial.Frame(p);Assert.Equal(64,frame.Length);Assert.Equal((byte)4,frame[0]);
        var spec=A75RgbTrial.ParseIdentity(frame);Assert.True(A75Safety.ApprovedFirmware(spec.KeyboardType,spec.FirmwareVersionNumeric));
        frame[8]=0x28;spec=A75RgbTrial.ParseIdentity(frame);Assert.False(A75Safety.ApprovedFirmware(spec.KeyboardType,spec.FirmwareVersionNumeric));
        frame[0]=0;Assert.Throws<InvalidOperationException>(()=>A75RgbTrial.ParseIdentity(frame));
        Assert.Throws<ArgumentException>(()=>A75RgbTrial.Frame(new byte[64]));
    }
}
