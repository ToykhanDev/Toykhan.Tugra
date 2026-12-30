namespace Toykhan.Tugra;

/// <summary>
/// Divides the data into the segments that take the fewest bits. It goes through the bytes once and keeps, for each mode, the cheapest way to
/// encode the data so far with a segment of that mode still open: each byte either goes on with that segment or starts a new one.
/// </summary>
internal static class QrSegmenter
{
    // Costs are counted in sixths of a bit, so that every character has a whole cost: a digit takes 10/3 bits, an alphanumeric character
    // 11/2 and a byte 8. A segment takes whole bits, so its cost is rounded up when it is closed.
    private const int UnitsPerBit = 6;
    private const int DigitUnits = 20;
    private const int AlphanumericUnits = 33;
    private const int ByteUnits = 48;

    private const int Modes = 3;
    private const int ModeBits = 4;

    // The cost of a mode that cannot hold the byte: more than any data costs, and far enough from the end of a long to be added to.
    private const long Impossible = long.MaxValue / 2;

    /// <summary>The shortest segments of the data. Of equally short ones, the choice is fixed.</summary>
    /// <param name="data">The bytes to encode.</param>
    /// <param name="version">The version of the symbol, 1 to 40, which sets the length of the segment headers.</param>
    /// <returns>The segments in the order of the data; none for empty data.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not between 1 and 40.</exception>
    internal static IReadOnlyList<QrSegment> Split(ReadOnlySpan<byte> data, int version)
    {
        Span<int> headers = stackalloc int[Modes];
        for (var mode = 0; mode < Modes; mode++)
        {
            headers[mode] = (ModeBits + QrTables.CharacterCountBits((QrMode)mode, version)) * UnitsPerBit;
        }

        if (data.IsEmpty)
        {
            return [];
        }

        // For each byte, two bits for each mode: the mode of the byte before it, when this byte is in that mode.
        var modesBefore = new byte[data.Length];
        Span<long> costs = stackalloc long[Modes];
        Span<long> next = stackalloc long[Modes];
        for (var mode = 0; mode < Modes; mode++)
        {
            var units = Units((QrMode)mode, data[0]);
            costs[mode] = units == 0 ? Impossible : headers[mode] + units;
        }

        for (var i = 1; i < data.Length; i++)
        {
            for (var mode = 0; mode < Modes; mode++)
            {
                var units = Units((QrMode)mode, data[i]);
                if (units == 0)
                {
                    next[mode] = Impossible;
                    continue;
                }

                // A tie goes to the open segment, and between new segments to the mode that comes first.
                var best = costs[mode];
                var before = mode;
                for (var other = 0; other < Modes; other++)
                {
                    var start = WholeBits(costs[other]) + headers[mode];
                    if (start < best)
                    {
                        best = start;
                        before = other;
                    }
                }

                next[mode] = best + units;
                modesBefore[i] |= (byte)(before << (2 * mode));
            }

            next.CopyTo(costs);
        }

        // The last segment is closed too; a tie goes to the mode that comes first.
        var last = 0;
        for (var mode = 1; mode < Modes; mode++)
        {
            if (WholeBits(costs[mode]) < WholeBits(costs[last]))
            {
                last = mode;
            }
        }

        return Trace(modesBefore, last);
    }

    // Goes back from the mode of the last byte. A new segment of the same mode is never cheaper than going on, so a segment starts exactly
    // where the mode changes.
    private static List<QrSegment> Trace(byte[] modesBefore, int mode)
    {
        var segments = new List<QrSegment>();
        var end = modesBefore.Length;
        for (var i = end - 1; i >= 0; i--)
        {
            var before = i == 0 ? -1 : (modesBefore[i] >> (2 * mode)) & 3;
            if (before != mode)
            {
                segments.Add(new QrSegment((QrMode)mode, i, end - i));
                end = i;
                mode = before;
            }
        }

        segments.Reverse();
        return segments;
    }

    private static long WholeBits(long units) => (units + UnitsPerBit - 1) / UnitsPerBit * UnitsPerBit;

    // The cost of a byte in a mode, or 0 when the mode cannot hold it.
    private static int Units(QrMode mode, byte value) => mode switch
    {
        QrMode.Numeric => char.IsAsciiDigit((char)value) ? DigitUnits : 0,
        QrMode.Alphanumeric => QrTables.AlphanumericValue(value) >= 0 ? AlphanumericUnits : 0,
        _ => ByteUnits,
    };
}
