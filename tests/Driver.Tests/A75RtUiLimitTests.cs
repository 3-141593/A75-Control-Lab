using WpfApp.Components.KeyboardView;
using Xunit;
namespace DrunkDeer.Tests;
public sealed class A75RtUiLimitTests
{
    [Theory]
    [InlineData(0.2, 1.8)]
    [InlineData(0.5, 1.5)]
    [InlineData(1.0, 1.0)]
    [InlineData(1.5, 0.5)]
    [InlineData(1.6, 0.4)]
    [InlineData(1.9, 0.1)]
    [InlineData(2.0, 0.0)]
    public void RemainingDownstrokeInTenths(double ap, double expected) =>
        Assert.Equal(expected, A75RtUiLimits.DownstrokeMax(ap), 8);
}
