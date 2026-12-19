using WpfApp;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class WindowPlacementBoundsTests
{
    [Fact] public void PositionOnLeftMonitorIsPreserved()
    {
        var saved=new WindowPlacementBounds(-1750,80,1200,800);
        Assert.Equal(saved,WindowPlacementBounds.Fit(saved,new(-1920,0,1920,1040)));
    }
    [Fact] public void MissingMonitorBoundsAreClampedOntoRemainingScreen()
    {
        var fitted=WindowPlacementBounds.Fit(new(-2500,-1000,1440,1000),new(0,0,1920,1040));
        Assert.Equal(new WindowPlacementBounds(0,0,1440,1000),fitted);
    }
    [Fact] public void ResolutionReductionKeepsTheWholeRestoredWindowVisible()
    {
        var fitted=WindowPlacementBounds.Fit(new(2000,400,2400,1400),new(1920,0,1280,680));
        Assert.Equal(new WindowPlacementBounds(1920,0,1280,680),fitted);
    }
    [Fact] public void NegativeVerticalMonitorAndWorkspaceOriginsRemainValid()
    {
        var saved=new WindowPlacementBounds(40,-1050,1100,700);
        Assert.Equal(saved,WindowPlacementBounds.Fit(saved,new(0,-1080,1920,1000)));
    }
    [Fact] public void RestoredWindowStaysInsideTopLeftTaskbarWorkspace()
    {
        // Workspace rect uses monitor origin; SetWindowPlacement accounts for
        // the taskbar offset. Do not add the offset again on every startup.
        var fitted=WindowPlacementBounds.Fit(new(-4,-10,1200,800),new(0,0,1840,1000));
        Assert.Equal(new WindowPlacementBounds(0,0,1200,800),fitted);
    }
}
