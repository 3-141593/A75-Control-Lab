using Driver;
using Xunit;
using static Driver.Packets;
namespace DrunkDeer.Tests;
public class A75LabTests
{
    [Fact] public void FirmwareApprovalFailsClosed()
    {
        Assert.True(A75Safety.ApprovedFirmware(75, 0x27));
        Assert.False(A75Safety.ApprovedFirmware(75, 0x28));
        Assert.False(A75Safety.ApprovedFirmware(750, 0x27));
        Assert.False(A75Safety.ApprovedFirmware(null, 0x27));
    }
    [Theory]
    [InlineData(A75Safety.Presence.Windows, "A75 connected (HID detected)")]
    [InlineData(A75Safety.Presence.Mac, "Possible A75 Mac mode (use original Fn2 + W)")]
    [InlineData(A75Safety.Presence.Ambiguous, "Multiple A75 interfaces (writes blocked)")]
    [InlineData(A75Safety.Presence.Unrecognized, "A75 interface unrecognized (writes blocked)")]
    [InlineData(A75Safety.Presence.Error, "USB detection unavailable")]
    [InlineData(A75Safety.Presence.Missing, "No matching A75 interface detected")]
    [InlineData(null, "Checking keyboard connection…")]
    public void PresenceLabelDistinguishesConnectionStates(A75Safety.Presence? presence, string expected)
    {
        Assert.Equal(expected, A75Safety.DescribePresence(presence));
    }
    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    [InlineData(10)] [InlineData(11)] [InlineData(12)] [InlineData(13)]
    [InlineData(14)] [InlineData(15)] [InlineData(16)] [InlineData(17)]
    [InlineData(18)] [InlineData(19)] [InlineData(20)]
    public void TenthMmPreservesWireScale(int tenths)
    {
        var p = new Profile { Keys_Array = Enumerable.Range(0,126).Select(_ => new KeySetting { Action_Point = tenths / 10m }).ToArray() };
        Assert.Equal(tenths*10, (int)p.GetActuationPoint(0));
        Assert.Equal(tenths*10, (int)p.BuildKeyPointBatch(WirePrecision.OldHighPrec, KeyPointType.ActuationPoint)[0][4]);
        Assert.Equal(tenths, (int)p.BuildKeyPointBatch(WirePrecision.Legacy, KeyPointType.ActuationPoint)[0][4]);
    }
}
