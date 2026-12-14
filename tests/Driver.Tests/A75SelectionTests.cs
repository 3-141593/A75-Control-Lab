using Driver;
using WpfApp.ViewModels;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75SelectionTests
{
    [Fact] public void PlainClicksToggleAndPreserveOtherKeys()
    {
        var vm=new KeyboardCanvasViewModel();
        vm.ToggleSelection("q"); vm.ToggleSelection("w");
        Assert.Equal(2,vm.SelectedKeys.Count);
        vm.ToggleSelection("q"); Assert.False(vm.SelectedKeys.Contains("q"));
        Assert.True(vm.SelectedKeys.Contains("w")); Assert.True(vm.DrawerOpen);
        vm.ToggleSelection("w"); Assert.Empty(vm.SelectedKeys); Assert.False(vm.DrawerOpen);
    }
    [Fact] public void RangeAddsToSelectionAndClearResetsAnchor()
    {
        var vm=new KeyboardCanvasViewModel();
        vm.ToggleSelection("a");vm.ToggleSelection("q");vm.SelectRange("e");
        foreach(var key in new[]{"a","q","w","e"})Assert.True(vm.SelectedKeys.Contains(key));
        vm.ClearSelection();Assert.Null(vm.SelectionAnchor);Assert.Empty(vm.SelectedKeys);
    }
}
