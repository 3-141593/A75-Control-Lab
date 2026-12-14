using Driver;
using Xunit;
using System.Text.Json;
namespace DrunkDeer.Tests;

public sealed class A75AdvancedTrialTests
{
    private static readonly Dictionary<string,string[]> Fixtures=JsonSerializer.Deserialize<Dictionary<string,string[]>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"A75AdvancedFixtures.json")))!;
    private static ProfileItem Sample(string label,int first,int second)
    {
        var p=Fixtures[label].Select(Convert.FromHexString).ToArray();
        decimal Value(int slot,int start)=>p[start+slot/59][4+slot%59]/100m;
        var item=new ProfileItem {
            Profile=new Profile {
                Keys_Array=Enumerable.Range(0,126).Select(i=>new KeySetting{Action_Point=Value(i,1),Downstroke=Value(i,4),Upstroke=Value(i,7)}).ToArray(),
                Settings=new ProfileSettings { RapidTriggerEnabled=true, LastWinEnabled=p[0][10]==1,ReleaseDualTriggerEnabled=p[0][10]==2 }
            },
            A75Draft=new A75Draft(),RemapProfile=new RemapProfile()
        };
        byte[][] pair=[[ (byte)first,(byte)second ]];
        if(item.Profile.Settings.LastWinEnabled)item.RemapProfile!.LwPairs=pair;
        else item.RemapProfile!.RdtPairs=pair;
        return item;
    }
    [Theory]
    [InlineData("lw-on",64,66)]
    [InlineData("lw-alt-pair",70,71)]
    [InlineData("rdt-on",43,45)]
    [InlineData("rdt-custom",43,45)]
    [InlineData("rdt-alt-pair",49,50)]
    public void CapturedAdvancedOverlayMatchesExactly(string label,int first,int second)
    {
        var item=Sample(label,first,second);
        item.A75Draft!.Remaps[2*128+70]=89;
        var plan=A75AdvancedTrial.Plan(item,false);
        Assert.True(A75AdvancedTrial.IsPlan(plan));
        Assert.Equal(plan.Select(Convert.ToHexString),A75RgbTrial.PreviewPerformance(item).Select(Convert.ToHexString));
        // The v0.18 performance builder preserves its established End mapping:
        // slot 99 is a gap and slot 100 is End. New captures have nondefault
        // values at slot 99; normalize only this known difference.
        var expected=Fixtures[label].Select(Convert.FromHexString).ToArray();
        expected[1+99/59][4+99%59]=200;
        expected[4+99/59][4+99%59]=1;
        expected[7+99/59][4+99%59]=1;
        Assert.Equal(expected.Select(Convert.ToHexString).ToArray(),plan[52..].Select(Convert.ToHexString).ToArray());
        Assert.Equal(89,plan[24+70/9][6+70%9*6+3]);
        Assert.DoesNotContain(plan,p=>p[0]==0xae);
        Assert.True(A75AdvancedTrial.IsPlan(A75AdvancedTrial.Plan(item,true)));
        plan[^1][62]=1;Assert.False(A75AdvancedTrial.IsPlan(plan));
    }
    [Fact] public void RefusesUnsupportedPairsAndConflictsBeforeWrites()
    {
        var item=Sample("lw-alt-pair",70,71);
        item.RemapProfile!.LwPairs=[[70,71],[64,66]];
        Assert.Throws<InvalidOperationException>(()=>A75AdvancedTrial.Plan(item,false));
        item.RemapProfile.LwPairs=[[0,71]];
        Assert.Throws<InvalidOperationException>(()=>A75AdvancedTrial.Plan(item,false));
        item.RemapProfile.LwPairs=[[70,71]];
        item.A75Draft!.Remaps[128+70]=4;
        Assert.Throws<InvalidOperationException>(()=>A75AdvancedTrial.Plan(item,false));
        item.A75Draft.Remaps.Clear();item.Profile.Settings.RapidTriggerEnabled=false;
        Assert.Throws<InvalidOperationException>(()=>A75AdvancedTrial.Plan(item,false));
    }
}
