namespace Toykhan.Tugra;

/// <summary>The CRC of the chunks of a PNG, which is that of ISO 3309 with the polynomial 0xEDB88320 in the reversed order of bits.</summary>
internal static class Crc32
{
    // The CRC of each byte value.
    private static readonly uint[] Table = MakeTable();

    /// <summary>The CRC of the bytes: it starts with all ones, and its ones complement is the result.</summary>
    internal static uint Compute(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc = Table[(byte)(crc ^ value)] ^ (crc >> 8);
        }

        return ~crc;
    }

    private static uint[] MakeTable()
    {
        var table = new uint[256];
        for (var i = 0; i < table.Length; i++)
        {
            var crc = (uint)i;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }

            table[i] = crc;
        }

        return table;
    }
}
