using System.Buffers.Binary;

namespace Toykhan.Tugra;

/// <summary>
/// A compressor to a zlib stream (RFC 1950 and 1951) that does the same on every system, which the one of the system need not. It writes one
/// block with the fixed Huffman codes, and its only matches are repeats of the byte before, taken as long as they go: images of codes are
/// mostly runs.
/// </summary>
internal static class Deflater
{
    private const int LeastMatch = 3;
    private const int LongestMatch = 258;
    private const int EndOfBlock = 256;
    private const int FirstLengthSymbol = 257;

    // The least length of each length code, and the extra bits that are added to it.
    private static ReadOnlySpan<ushort> LengthBase =>
        [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];

    private static ReadOnlySpan<byte> LengthExtraBits => [0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0];

    /// <summary>The bytes as a zlib stream.</summary>
    internal static byte[] Compress(ReadOnlySpan<byte> data)
    {
        using var output = new MemoryStream();
        // Deflate with a window of 32 K bytes, no dictionary, the fastest level; the two bytes are a multiple of 31.
        output.WriteByte(0x78);
        output.WriteByte(0x01);

        var bits = new BitWriter(output);
        // The last block, with the fixed codes (BTYPE 01).
        bits.Write(1, 1);
        bits.Write(1, 2);

        var position = 0;
        while (position < data.Length)
        {
            var length = position > 0 ? RunLength(data[position..], data[position - 1]) : 0;
            if (length >= LeastMatch)
            {
                WriteMatch(bits, length);
                position += length;
            }
            else
            {
                WriteSymbol(bits, data[position]);
                position++;
            }
        }

        WriteSymbol(bits, EndOfBlock);
        bits.Flush();

        Span<byte> check = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(check, Adler32.Compute(data));
        output.Write(check);

        return output.ToArray();
    }

    // How many bytes at the start are the given one, up to the longest match.
    private static int RunLength(ReadOnlySpan<byte> data, byte value)
    {
        var most = Math.Min(data.Length, LongestMatch);
        var other = data[..most].IndexOfAnyExcept(value);

        return other < 0 ? most : other;
    }

    // A match of a length at a distance of 1.
    private static void WriteMatch(BitWriter bits, int length)
    {
        var code = LengthBase.Length - 1;
        while (LengthBase[code] > length)
        {
            code--;
        }

        WriteSymbol(bits, FirstLengthSymbol + code);
        bits.Write(length - LengthBase[code], LengthExtraBits[code]);
        // Distance code 0, which is a distance of 1: 5 bits, and no extra bits.
        bits.WriteCode(0, 5);
    }

    // The fixed code of a literal, of the end of the block or of a length.
    private static void WriteSymbol(BitWriter bits, int symbol)
    {
        if (symbol < 144)
        {
            bits.WriteCode(0b0011_0000 + symbol, 8);
        }
        else if (symbol < EndOfBlock)
        {
            bits.WriteCode(0b1_1001_0000 + symbol - 144, 9);
        }
        else if (symbol < 280)
        {
            bits.WriteCode(symbol - EndOfBlock, 7);
        }
        else
        {
            bits.WriteCode(0b1100_0000 + symbol - 280, 8);
        }
    }

    // Packs the bits into bytes from the lowest bit of each.
    private sealed class BitWriter(Stream output)
    {
        private int _pending;
        private int _count;

        // A number, its lowest bit first.
        internal void Write(int value, int length)
        {
            _pending |= value << _count;
            _count += length;
            while (_count >= 8)
            {
                output.WriteByte((byte)_pending);
                _pending >>= 8;
                _count -= 8;
            }
        }

        // A Huffman code, its highest bit first.
        internal void WriteCode(int code, int length)
        {
            var reversed = 0;
            for (var i = 0; i < length; i++)
            {
                reversed = (reversed << 1) | ((code >> i) & 1);
            }

            Write(reversed, length);
        }

        // The last byte, filled with zeros.
        internal void Flush()
        {
            if (_count > 0)
            {
                Write(0, 8 - _count);
            }
        }
    }
}
