namespace Toykhan.Tugra;

/// <summary>
/// The two bit strings that describe a symbol to its reader: the format, with the error correction level and the mask, and the version. Each
/// is its data followed by the correction bits of a BCH code, the remainder of the data, shifted up, divided by the generator of the code.
/// </summary>
internal static class QrFormatInfo
{
    // x^10 + x^8 + x^5 + x^4 + x^2 + x + 1.
    private const int FormatGenerator = 0b10100110111;
    private const int FormatCorrectionBits = 10;

    // Keeps the format from being all light.
    private const int FormatXor = 0b101010000010010;

    // x^12 + x^11 + x^10 + x^9 + x^8 + x^5 + x^2 + 1.
    private const int VersionGenerator = 0b1111100100101;
    private const int VersionCorrectionBits = 12;

    /// <summary>The 15 bits of the format of a level and a mask, as they are drawn.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The level is not one of the four, or the mask is not between 0 and 7.</exception>
    internal static int Format(QrErrorCorrection level, int mask)
    {
        // The bits of the levels are not in the order of the levels.
        var levelBits = level switch
        {
            QrErrorCorrection.Low => 0b01,
            QrErrorCorrection.Medium => 0b00,
            QrErrorCorrection.Quartile => 0b11,
            QrErrorCorrection.High => 0b10,
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, "The error correction level must be Low, Medium, Quartile or High."),
        };
        ArgumentOutOfRangeException.ThrowIfNegative(mask);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mask, QrMask.Count - 1);

        return Append((levelBits << 3) | mask, FormatGenerator, FormatCorrectionBits) ^ FormatXor;
    }

    /// <summary>The 18 bits of the version string, which symbols of version 7 and above carry.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not between 7 and 40.</exception>
    internal static int Version(int version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 7);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(version, QrTables.MaxVersion);

        return Append(version, VersionGenerator, VersionCorrectionBits);
    }

    // The data followed by its correction bits. The data has at most 6 bits, so that a division step per bit is all that is needed.
    private static int Append(int data, int generator, int correctionBits)
    {
        var remainder = data << correctionBits;
        for (var bit = 5; bit >= 0; bit--)
        {
            if ((remainder & (1 << (bit + correctionBits))) != 0)
            {
                remainder ^= generator << bit;
            }
        }

        return (data << correctionBits) | remainder;
    }
}
