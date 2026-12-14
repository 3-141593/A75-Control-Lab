using System.Text.Json;
using Driver;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75RgbTests
{
    [Fact] public void AllCapturedRgbSequencesMatch()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"A75RgbCaptureFixtures.json")));
        int count=0;
        foreach(var entry in doc.RootElement.EnumerateArray())
        {
            var expected=entry.GetProperty("reports").EnumerateArray().Select(v=>v.GetString()!).ToArray();
            var p=Convert.FromHexString(expected[0]);
            byte[][] actual;
            if(p[4]!=19) actual=[A75CapturedProtocol.Lighting(p[4],p[5],p[6],p[7])];
            else
            {
                Dictionary<int,int> colors=new();
                foreach(var line in expected){var b=Convert.FromHexString(line);for(int i=8;i<63 && b[i]!=255;i+=4) colors.Add(b[i]-128,(b[i+1]<<16)|(b[i+2]<<8)|b[i+3]);}
                Assert.Equal(82,colors.Count);actual=A75LightingProtocol.Custom(colors,p[6]);
            }
            Assert.Equal(expected,actual.Select(x=>Convert.ToHexString(x)).ToArray());count+=actual.Length;
        }
        Assert.True(count>500);
    }
    [Fact] public void DraftRoundtripAndIsolation()
    {
        var d=new A75Draft{Mode=19}; d.Remaps[2*128+43]=89; d.Colors[43]=0xc137cd;
        var p=new ProfileItem{Profile=new Profile(),A75Draft=d};
        var q=JsonSerializer.Deserialize<ProfileItem>(JsonSerializer.Serialize(p))!.A75Draft!;
        Assert.Equal(d.BuildLighting().Select(x=>Convert.ToHexString(x)).ToArray(),q.BuildLighting().Select(x=>Convert.ToHexString(x)).ToArray());
        Assert.Equal(d.BuildRemap().Snapshot().Select(x=>Convert.ToHexString(x)).ToArray(),q.BuildRemap().Snapshot().Select(x=>Convert.ToHexString(x)).ToArray());
        var copy=d.Copy();copy.Colors[43]=0;copy.Remaps.Clear();Assert.Equal(0xc137cd,d.Colors[43]);Assert.Single(d.Remaps);
    }
    [Fact] public void RejectsUnknownLedAndInvalidDraft()
    {
        Assert.Throws<ArgumentException>(()=>A75LightingProtocol.Custom(new Dictionary<int,int>{{1,0xff0000}}));
        Assert.Throws<ArgumentException>(()=>A75LightingProtocol.Custom(new Dictionary<int,int>{{43,0x1000000}}));
        Assert.Throws<ArgumentOutOfRangeException>(()=>A75LightingProtocol.Custom(new Dictionary<int,int>(),10));
        var d=new A75Draft();d.Remaps[2*128+43]=-2;Assert.Throws<ArgumentException>(()=>d.BuildRemap());
        Assert.False(A75Safety.LiveEnabled);
    }
}
