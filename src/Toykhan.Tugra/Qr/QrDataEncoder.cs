using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>Writes segments as the data codewords of a symbol and finds the version that holds them.</summary>
internal static class QrDataEncoder
{
    private const int ModeBits = 4;
    private const int TerminatorBits = 4;

    // The digits of the largest symbol; every other mode holds fewer bytes.
    private const int MaxDataLength = 7089;

    // The two codewords that fill the rest of the symbol, in turn.
    private const byte FirstPadding = 0xEC;
    private const byte SecondPadding = 0x11;

    /// <summary>The bits of the segments with their headers, without the terminator and the padding.</summary>
    /// <returns>The number of bits, or <see cref="int.MaxValue"/> when there are more.</returns>
    internal static int BitLength(ReadOnlySpan<byte> data, IReadOnlyList<QrSegment> segments, int version)
    {
        var bits = 0L;
        foreach (var segment in segments)
        {
            long length = segment.Length;

            // Three digits take ten bits and two alphanumeric characters eleven; a shorter last group takes its share, rounded up.
            var payload = segment.Mode switch
            {
                QrMode.Numeric => ((10 * length) + 2) / 3,
                QrMode.Alphanumeric => ((11 * length) + 1) / 2,
                _ => 8 * length,
            };
            bits += ModeBits + QrTables.CharacterCountBits(segment.Mode, version) + payload;
        }

        return (int)Math.Min(bits, int.MaxValue);
    }

    /// <summary>The data codewords of a symbol: the segments, the terminator, the zeros up to a codeword and the padding.</summary>
    /// <param name="data">The bytes that the segments are runs of.</param>
    /// <param name="segments">The segments, each of which holds only what its mode can.</param>
    /// <param name="version">The version of the symbol.</param>
    /// <param name="level">The error correction level of the symbol.</param>
    /// <exception cref="ArgumentException">The segments do not fit the symbol.</exception>
    internal static byte[] DataCodewords(ReadOnlySpan<byte> data, IReadOnlyList<QrSegment> segments, int version, QrErrorCorrection level)
    {
        var codewords = new byte[QrTables.Blocks(version, level).DataCodewords];
        var capacity = 8 * codewords.Length;
        var bits = BitLength(data, segments, version);
        if (bits > capacity)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture, $"The segments need {bits} bits; version {version} at level {level} holds {capacity} bits.");
            throw new ArgumentException(message, nameof(segments));
        }

        var position = 0;
        foreach (var segment in segments)
        {
            var part = data.Slice(segment.Start, segment.Length);
            var indicator = segment.Mode switch { QrMode.Numeric => 0b0001, QrMode.Alphanumeric => 0b0010, _ => 0b0100 };
            Append(codewords, ref position, indicator, ModeBits);
            Append(codewords, ref position, segment.Length, QrTables.CharacterCountBits(segment.Mode, version));

            switch (segment.Mode)
            {
                case QrMode.Numeric:
                    AppendDigits(codewords, ref position, part);
                    break;
                case QrMode.Alphanumeric:
                    AppendAlphanumeric(codewords, ref position, part);
                    break;
                default:
                    foreach (var value in part)
                    {
                        Append(codewords, ref position, value, 8);
                    }

                    break;
            }
        }

        // The terminator, cut short at the end of the symbol, and the zeros up to the next codeword are there already.
        var used = (position + TerminatorBits + 7) / 8;
        for (var i = used; i < codewords.Length; i++)
        {
            codewords[i] = (i - used) % 2 == 0 ? FirstPadding : SecondPadding;
        }

        return codewords;
    }

    /// <summary>The smallest version in a range that holds the data, with the shortest segments of the data for it.</summary>
    /// <param name="data">The bytes to encode.</param>
    /// <param name="level">The error correction level of the symbol.</param>
    /// <param name="minVersion">The smallest version that may be chosen.</param>
    /// <param name="maxVersion">The largest version that may be chosen.</param>
    /// <param name="paramName">The name that the caller gave the data, for the exception.</param>
    /// <exception cref="ArgumentException">The data does not fit a symbol of <paramref name="maxVersion"/>.</exception>
    internal static (int Version, IReadOnlyList<QrSegment> Segments) Choose(
        ReadOnlySpan<byte> data, QrErrorCorrection level, int minVersion, int maxVersion, string paramName)
    {
        IReadOnlyList<QrSegment> segments = [];
        var bits = 0;

        // Data that no symbol holds is split only once, for the number of bits that the message names.
        var first = data.Length > MaxDataLength ? maxVersion : minVersion;
        for (var version = first; version <= maxVersion; version++)
        {
            // The segment headers, and with them the shortest segments, change only at versions 10 and 27.
            if (version == first || version is 10 or 27)
            {
                segments = QrSegmenter.Split(data, version);
                bits = BitLength(data, segments, version);
            }

            if (bits <= 8 * QrTables.Blocks(version, level).DataCodewords)
            {
                return (version, segments);
            }
        }

        var capacity = 8 * QrTables.Blocks(maxVersion, level).DataCodewords;
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"The data is {data.Length} bytes and needs {bits} bits; a QR code of version {maxVersion} at level {level} holds {capacity} bits.");
        throw new ArgumentException(message, paramName);
    }

    // A group has ten bits for three digits whatever its value, also with leading zeros: a reader knows its width only from the count.
    private static void AppendDigits(byte[] codewords, ref int position, ReadOnlySpan<byte> digits)
    {
        for (var i = 0; i < digits.Length; i += 3)
        {
            var group = digits.Slice(i, Math.Min(3, digits.Length - i));
            var value = 0;
            foreach (var digit in group)
            {
                value = (value * 10) + (digit - '0');
            }

            // 4, 7 or 10 bits for 1, 2 or 3 digits.
            Append(codewords, ref position, value, (3 * group.Length) + 1);
        }
    }

    private static void AppendAlphanumeric(byte[] codewords, ref int position, ReadOnlySpan<byte> characters)
    {
        for (var i = 0; i + 1 < characters.Length; i += 2)
        {
            var pair = (45 * QrTables.AlphanumericValue(characters[i])) + QrTables.AlphanumericValue(characters[i + 1]);
            Append(codewords, ref position, pair, 11);
        }

        if (characters.Length % 2 != 0)
        {
            Append(codewords, ref position, QrTables.AlphanumericValue(characters[^1]), 6);
        }
    }

    // Writes the low bits of a value, the highest first, into codewords that start as zeros.
    private static void Append(byte[] codewords, ref int position, int value, int count)
    {
        for (var bit = count - 1; bit >= 0; bit--, position++)
        {
            codewords[position / 8] |= (byte)(((value >> bit) & 1) << (7 - (position % 8)));
        }
    }
}
