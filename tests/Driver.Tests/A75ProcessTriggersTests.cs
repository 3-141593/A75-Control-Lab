using Driver;
using WpfApp.Profile;
using Xunit;

namespace DrunkDeer.Tests;

public sealed class A75ProcessTriggersTests
{
    private static ProfileItem Item(string name, params string[] paths) => new()
    {
        Name = name, Profile = new Driver.Profile(), ProcessTriggers = paths
    };

    [Fact]
    public void DuplicatePathsAreCaseInsensitiveAndSlashIndependent()
    {
        var unique = A75ProcessTriggers.Unique([@"C:\Apps\Game.exe", "c:/apps/GAME.EXE", "", " ", @"D:\Apps\Game.exe"]);
        Assert.Equal(new[] { @"C:\Apps\Game.exe", @"D:\Apps\Game.exe" }, unique);
    }

    [Fact]
    public void EditingOneTargetDoesNotChangeTheOthers()
    {
        var typing = Item("Typing", @"C:\Apps\Editor.exe");
        var gaming = Item("Gaming");
        var test = Item("Test");
        ProfileItem[] profiles = [typing, gaming, test];
        Assert.Same(typing, A75ProcessTriggers.OtherOwner(profiles, gaming, "c:/apps/editor.exe"));
        Assert.Null(A75ProcessTriggers.OtherOwner(profiles, gaming, @"C:\Apps\Game.exe"));
        gaming.ProcessTriggers = A75ProcessTriggers.Unique([@"C:\Apps\Game.exe", @"c:\apps\game.exe"]);
        Assert.Single(gaming.ProcessTriggers);
        Assert.Equal(new[] { @"C:\Apps\Editor.exe" }, typing.ProcessTriggers);
        Assert.Empty(test.ProcessTriggers);
        Assert.Null(A75ProcessTriggers.OtherOwner(profiles, gaming, @"C:\Apps\Game.exe"));
        Assert.Same(gaming, Assert.Single(A75ProcessTriggers.Owners(profiles, @"C:\Apps\GAME.exe")));
    }

    [Fact]
    public void ExistingCrossProfileConflictIsNotSilentlyReassigned()
    {
        var one = Item("One", @"C:\Apps\Game.exe");
        var two = Item("Two", "c:/apps/game.exe");
        ProfileItem[] profiles = [one, two];
        Assert.Equal(2, A75ProcessTriggers.Owners(profiles, @"C:\Apps\Game.exe").Length);
        two.ProcessTriggers = two.ProcessTriggers.Where(p => !A75ProcessTriggers.Same(p, @"C:\Apps\Game.exe")).ToArray();
        Assert.Empty(two.ProcessTriggers);
        Assert.Same(one, Assert.Single(A75ProcessTriggers.Owners(profiles, @"C:\Apps\Game.exe")));
        Assert.Empty(A75ProcessTriggers.Owners(profiles, ""));
    }
}
