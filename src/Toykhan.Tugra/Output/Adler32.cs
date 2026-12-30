namespace Toykhan.Tugra;

/// <summary>The checksum at the end of a zlib stream (RFC 1950).</summary>
internal static class Adler32
{
    // The largest prime below 65536.
    private const uint Modulus = 65521;

    // So many bytes can be added before the sums, which start below the modulus, might not fit in 32 bits.
    private const int Block = 5552;

    /// <summary>The checksum of the bytes: the sum of the sums in the high half, one plus the sum of the bytes in the low half.</summary>
    internal static uint Compute(ReadOnlySpan<byte> data)
    {
        uint a = 1;
        uint b = 0;
        while (!data.IsEmpty)
        {
            var length = Math.Min(data.Length, Block);
            foreach (var value in data[..length])
            {
                a += value;
                b += a;
            }

            a %= Modulus;
            b %= Modulus;
            data = data[length..];
        }

        return (b << 16) | a;
    }
}
