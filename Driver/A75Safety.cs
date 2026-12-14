using HidSharp;
namespace Driver;

// Exact observed A75 ANSI interface. Add new firmware only after reviewing
// an official capture and validating its configuration protocol.
public static class A75Safety
{
    public static bool DetectEnabled { get; set; }
    public static bool LiveEnabled => false;
    private static string? approvedPath;
    private static readonly byte[] Descriptor = Convert.FromHexString("0600FF0900A10185040900150025FF35004500650055007508953F810209009102C100");
    public static bool ApprovedFirmware(int? type, ushort firmware) => type == 75 && firmware == 0x0027;
    public static bool Matches(HidDevice d)
    {
        try { return d.VendorID == 0x352D && d.ProductID == 0x2383 &&
            d.GetMaxInputReportLength() == 64 && d.GetMaxOutputReportLength() == 64 &&
            d.GetRawReportDescriptor().SequenceEqual(Descriptor); }
        catch { return false; }
    }
    public static bool MatchesMac(HidDevice d)
    {
        try { return d.VendorID==0x05ac && d.ProductID==0x024f &&
            d.GetMaxInputReportLength()==64 && d.GetMaxOutputReportLength()==64 &&
            d.GetRawReportDescriptor().SequenceEqual(Descriptor); }
        catch { return false; }
    }
    public enum Presence { Missing, Windows, Mac, Ambiguous, Unrecognized, Error }
    // Presentation only: enumeration does not establish firmware compatibility.
    public static string DescribePresence(Presence? presence) => presence switch
    {
        Presence.Windows => "A75 connected (HID detected)",
        Presence.Mac => "Possible A75 Mac mode (use original Fn2 + W)",
        Presence.Ambiguous => "Multiple A75 interfaces (writes blocked)",
        Presence.Unrecognized => "A75 interface unrecognized (writes blocked)",
        Presence.Error => "USB detection unavailable",
        Presence.Missing => "No matching A75 interface detected",
        _ => "Checking keyboard connection…"
    };
    public static Presence ObservePresence()
    {
        try
        {
            var devices=DeviceList.Local.GetHidDevices().ToArray();
            int windows=devices.Count(Matches);
            int mac=devices.Count(MatchesMac);
            if(windows+mac>1)return Presence.Ambiguous;
            if(windows==1)return Presence.Windows;
            if(mac==1)return Presence.Mac;
            if(devices.Any(d=>d.VendorID==0x352d && d.ProductID==0x2383))return Presence.Unrecognized;
            return Presence.Missing;
        }
        catch { return Presence.Error; }
    }
    internal static void ClearApproval() => System.Threading.Volatile.Write(ref approvedPath, null);
    internal static void Approve(HidDevice d) => System.Threading.Volatile.Write(ref approvedPath, d.DevicePath);
    public static bool Allows(HidDevice d, byte[] packet)
    {
        if (!DetectEnabled || packet.Length != 63 || !Matches(d)) return false;
        if (packet.SequenceEqual(Packets.IDENTITY_PACKET)) return true;
        // This build cannot send any configuration packet.
        return false;
    }
}
