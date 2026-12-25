using WpfApp;
using Xunit;

namespace DrunkDeer.Tests;

public sealed class StartupGateTests
{
    private static (StartupGate.Result Result, TimeSpan Elapsed) Simulate(
        Func<TimeSpan, bool> shellReady, Func<TimeSpan, bool>? anotherInstance = null)
    {
        var time = TimeSpan.Zero;
        var result = StartupGate.Wait(() => shellReady(time),
            () => anotherInstance?.Invoke(time) ?? false,
            () => time, delay => time += delay);
        return (result, time);
    }

    [Fact]
    public void HealthyShellGetsQuietPeriodAndStableReadiness()
    {
        var outcome = Simulate(time =>
        {
            Assert.True(time >= StartupGate.InitialDelay);
            return true;
        });
        Assert.Equal(StartupGate.Result.Ready, outcome.Result);
        Assert.Equal(TimeSpan.FromSeconds(18), outcome.Elapsed);
    }

    [Fact]
    public void SlowShellIsAllowedToRecover()
    {
        var outcome = Simulate(time => time >= TimeSpan.FromSeconds(45));
        Assert.Equal(StartupGate.Result.Ready, outcome.Result);
        Assert.Equal(TimeSpan.FromSeconds(48), outcome.Elapsed);
    }

    [Fact]
    public void InterruptedReadinessResetsStabilityPeriod()
    {
        var outcome = Simulate(time => time.TotalSeconds != 17);
        Assert.Equal(StartupGate.Result.Ready, outcome.Result);
        Assert.Equal(TimeSpan.FromSeconds(21), outcome.Elapsed);
    }

    [Fact]
    public void MissingShellTimesOutWithoutInitializing()
    {
        var outcome = Simulate(_ => false);
        Assert.Equal(StartupGate.Result.ShellUnavailable, outcome.Result);
        Assert.Equal(StartupGate.Timeout, outcome.Elapsed);
    }

    [Fact]
    public void ManualLaunchWinsDuringWait()
    {
        var outcome = Simulate(_ => throw new InvalidOperationException("Too early to probe shell"),
            time => time >= TimeSpan.FromSeconds(5));
        Assert.Equal(StartupGate.Result.AnotherInstance, outcome.Result);
        Assert.Equal(TimeSpan.FromSeconds(5), outcome.Elapsed);
    }

    [Fact]
    public void ExistingInstanceSkipsLoginImmediately()
    {
        var outcome = Simulate(_ => throw new InvalidOperationException("Duplicate launch"),
            _ => true);
        Assert.Equal(StartupGate.Result.AnotherInstance, outcome.Result);
        Assert.Equal(TimeSpan.Zero, outcome.Elapsed);
    }

    [Fact]
    public void ShellRecoveringAtDeadlineDoesNotBypassTimeout()
    {
        var outcome = Simulate(time => time.TotalSeconds >= 117);
        Assert.Equal(StartupGate.Result.ShellUnavailable, outcome.Result);
        Assert.Equal(StartupGate.Timeout, outcome.Elapsed);
    }
}
