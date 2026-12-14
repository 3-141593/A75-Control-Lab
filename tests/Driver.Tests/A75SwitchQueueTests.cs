using WpfApp.Profile;
using Xunit;
namespace DrunkDeer.Tests;

public sealed class A75SwitchQueueTests
{
    [Fact]
    public void NewSessionNeverQueuesUntilOptedIn()
    {
        var q = new A75SwitchQueue<string>();
        Assert.False(q.Enabled);
        Assert.False(q.Queue("Typing"));
        Assert.Null(q.Take());
        q.SetEnabled(true);
        Assert.Null(q.Take()); // enabling is not a request
    }
    [Fact]
    public void LatestTargetWinsAndIsConsumedOnlyOnce()
    {
        var q = new A75SwitchQueue<string>();
        q.SetEnabled(true);
        Assert.True(q.Queue("Typing"));
        Assert.True(q.Queue("Gaming"));
        Assert.Equal("Gaming", q.Take());
        Assert.Null(q.Take());
    }
    [Fact]
    public void ManualApplyOrProfileChangeCancelsWithoutDisabling()
    {
        var q = new A75SwitchQueue<string>();
        q.SetEnabled(true);
        q.Queue("Gaming");
        q.Cancel();
        Assert.True(q.Enabled);
        Assert.Null(q.Take());
        Assert.True(q.Queue("Typing"));
        Assert.Equal("Typing", q.Take());
    }
    [Fact]
    public void DisableOrFailureDropsPendingAndNoRetryAfterEnable()
    {
        var q = new A75SwitchQueue<string>();
        q.SetEnabled(true);
        q.Queue("Gaming");
        q.SetEnabled(false);
        Assert.False(q.Queue("Typing"));
        Assert.Null(q.Take());
        q.SetEnabled(true);
        Assert.Null(q.Take());
    }
}
