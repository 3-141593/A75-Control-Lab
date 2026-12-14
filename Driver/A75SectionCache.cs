namespace Driver;

internal enum A75Section { Performance, Remap, Lighting }

// Session-only knowledge of successfully transmitted configuration, not firmware readback.
internal sealed class A75SectionCache
{
    private readonly Dictionary<A75Section, byte[][]> known = new();
    public bool Matches(A75Section section, byte[][] packets) =>
        known.TryGetValue(section, out var previous) && previous.Length == packets.Length &&
        previous.Zip(packets).All(pair => pair.First.AsSpan().SequenceEqual(pair.Second));
    public void Remember(A75Section section, byte[][] packets) =>
        known[section] = packets.Select(packet => packet.ToArray()).ToArray();
    public void Forget(A75Section section) => known.Remove(section);
    public void Clear() => known.Clear();
    public (A75Section Section, byte[][] Packets)[] Select(byte[][] full, bool changesOnly)
    {
        var sections = new List<(A75Section Section, byte[][] Packets)> {
            (A75Section.Performance, full[..10]), (A75Section.Remap, full[10..52]) };
        if (full.Length > 52) sections.Add((A75Section.Lighting, full[52..]));
        // Original A75 0x0027 trial: the user's log shows correct RGB bytes
        // after a remap-only table, but lighting did not reliably take effect.
        // Preserve the previously working complete sequence whenever remap
        // changes (or its prior state is unknown). Global mode still omits RGB.
        if (!changesOnly || !Matches(A75Section.Remap, full[10..52]))
            return sections.ToArray();
        return sections.Where(s => !Matches(s.Section, s.Packets)).ToArray();
    }
}
