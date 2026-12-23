namespace Toykhan.Tugra;

/// <summary>How the codewords of a symbol are divided into blocks, each of which has its own correction codewords.</summary>
/// <param name="EccPerBlock">The correction codewords of every block.</param>
/// <param name="Group1Blocks">The blocks of the first group.</param>
/// <param name="Group1DataCodewords">The data codewords of each block of the first group.</param>
/// <param name="Group2Blocks">The blocks of the second group, 0 when there is one group.</param>
/// <param name="Group2DataCodewords">The data codewords of each block of the second group, one more than in the first; 0 when there is none.</param>
internal readonly record struct QrBlockLayout(int EccPerBlock, int Group1Blocks, int Group1DataCodewords, int Group2Blocks, int Group2DataCodewords)
{
    /// <summary>The data codewords of the symbol.</summary>
    internal int DataCodewords => (Group1Blocks * Group1DataCodewords) + (Group2Blocks * Group2DataCodewords);

    /// <summary>The data and correction codewords of the symbol.</summary>
    internal int TotalCodewords => DataCodewords + (Blocks * EccPerBlock);

    /// <summary>The blocks of both groups.</summary>
    internal int Blocks => Group1Blocks + Group2Blocks;
}

/// <summary>The numbers of the QR symbol that follow from its version and error correction level.</summary>
internal static class QrTables
{
    /// <summary>The largest version; the smallest is 1.</summary>
    internal const int MaxVersion = 40;
    private const int Levels = 4;
    private const int Fields = 5;

    // The centers of the alignment patterns of each version, used as both row and column coordinates.
    private static readonly byte[][] Alignment =
    [
        [],
        [6, 18],
        [6, 22],
        [6, 26],
        [6, 30],
        [6, 34],
        [6, 22, 38],
        [6, 24, 42],
        [6, 26, 46],
        [6, 28, 50],
        [6, 30, 54],
        [6, 32, 58],
        [6, 34, 62],
        [6, 26, 46, 66],
        [6, 26, 48, 70],
        [6, 26, 50, 74],
        [6, 30, 54, 78],
        [6, 30, 56, 82],
        [6, 30, 58, 86],
        [6, 34, 62, 90],
        [6, 28, 50, 72, 94],
        [6, 26, 50, 74, 98],
        [6, 30, 54, 78, 102],
        [6, 28, 54, 80, 106],
        [6, 32, 58, 84, 110],
        [6, 30, 58, 86, 114],
        [6, 34, 62, 90, 118],
        [6, 26, 50, 74, 98, 122],
        [6, 30, 54, 78, 102, 126],
        [6, 26, 52, 78, 104, 130],
        [6, 30, 56, 82, 108, 134],
        [6, 34, 60, 86, 112, 138],
        [6, 30, 58, 86, 114, 142],
        [6, 34, 62, 90, 118, 146],
        [6, 30, 54, 78, 102, 126, 150],
        [6, 24, 50, 76, 102, 128, 154],
        [6, 28, 54, 80, 106, 132, 158],
        [6, 32, 58, 84, 110, 136, 162],
        [6, 26, 54, 82, 110, 138, 166],
        [6, 30, 58, 86, 114, 142, 170],
    ];

    // For every version the levels L, M, Q, H, and for each of them the five numbers of QrBlockLayout, in its order.
    private static ReadOnlySpan<byte> BlockTable =>
    [
        7, 1, 19, 0, 0,  10, 1, 16, 0, 0,  13, 1, 13, 0, 0,  17, 1, 9, 0, 0, // 1
        10, 1, 34, 0, 0,  16, 1, 28, 0, 0,  22, 1, 22, 0, 0,  28, 1, 16, 0, 0, // 2
        15, 1, 55, 0, 0,  26, 1, 44, 0, 0,  18, 2, 17, 0, 0,  22, 2, 13, 0, 0, // 3
        20, 1, 80, 0, 0,  18, 2, 32, 0, 0,  26, 2, 24, 0, 0,  16, 4, 9, 0, 0, // 4
        26, 1, 108, 0, 0,  24, 2, 43, 0, 0,  18, 2, 15, 2, 16,  22, 2, 11, 2, 12, // 5
        18, 2, 68, 0, 0,  16, 4, 27, 0, 0,  24, 4, 19, 0, 0,  28, 4, 15, 0, 0, // 6
        20, 2, 78, 0, 0,  18, 4, 31, 0, 0,  18, 2, 14, 4, 15,  26, 4, 13, 1, 14, // 7
        24, 2, 97, 0, 0,  22, 2, 38, 2, 39,  22, 4, 18, 2, 19,  26, 4, 14, 2, 15, // 8
        30, 2, 116, 0, 0,  22, 3, 36, 2, 37,  20, 4, 16, 4, 17,  24, 4, 12, 4, 13, // 9
        18, 2, 68, 2, 69,  26, 4, 43, 1, 44,  24, 6, 19, 2, 20,  28, 6, 15, 2, 16, // 10
        20, 4, 81, 0, 0,  30, 1, 50, 4, 51,  28, 4, 22, 4, 23,  24, 3, 12, 8, 13, // 11
        24, 2, 92, 2, 93,  22, 6, 36, 2, 37,  26, 4, 20, 6, 21,  28, 7, 14, 4, 15, // 12
        26, 4, 107, 0, 0,  22, 8, 37, 1, 38,  24, 8, 20, 4, 21,  22, 12, 11, 4, 12, // 13
        30, 3, 115, 1, 116,  24, 4, 40, 5, 41,  20, 11, 16, 5, 17,  24, 11, 12, 5, 13, // 14
        22, 5, 87, 1, 88,  24, 5, 41, 5, 42,  30, 5, 24, 7, 25,  24, 11, 12, 7, 13, // 15
        24, 5, 98, 1, 99,  28, 7, 45, 3, 46,  24, 15, 19, 2, 20,  30, 3, 15, 13, 16, // 16
        28, 1, 107, 5, 108,  28, 10, 46, 1, 47,  28, 1, 22, 15, 23,  28, 2, 14, 17, 15, // 17
        30, 5, 120, 1, 121,  26, 9, 43, 4, 44,  28, 17, 22, 1, 23,  28, 2, 14, 19, 15, // 18
        28, 3, 113, 4, 114,  26, 3, 44, 11, 45,  26, 17, 21, 4, 22,  26, 9, 13, 16, 14, // 19
        28, 3, 107, 5, 108,  26, 3, 41, 13, 42,  30, 15, 24, 5, 25,  28, 15, 15, 10, 16, // 20
        28, 4, 116, 4, 117,  26, 17, 42, 0, 0,  28, 17, 22, 6, 23,  30, 19, 16, 6, 17, // 21
        28, 2, 111, 7, 112,  28, 17, 46, 0, 0,  30, 7, 24, 16, 25,  24, 34, 13, 0, 0, // 22
        30, 4, 121, 5, 122,  28, 4, 47, 14, 48,  30, 11, 24, 14, 25,  30, 16, 15, 14, 16, // 23
        30, 6, 117, 4, 118,  28, 6, 45, 14, 46,  30, 11, 24, 16, 25,  30, 30, 16, 2, 17, // 24
        26, 8, 106, 4, 107,  28, 8, 47, 13, 48,  30, 7, 24, 22, 25,  30, 22, 15, 13, 16, // 25
        28, 10, 114, 2, 115,  28, 19, 46, 4, 47,  28, 28, 22, 6, 23,  30, 33, 16, 4, 17, // 26
        30, 8, 122, 4, 123,  28, 22, 45, 3, 46,  30, 8, 23, 26, 24,  30, 12, 15, 28, 16, // 27
        30, 3, 117, 10, 118,  28, 3, 45, 23, 46,  30, 4, 24, 31, 25,  30, 11, 15, 31, 16, // 28
        30, 7, 116, 7, 117,  28, 21, 45, 7, 46,  30, 1, 23, 37, 24,  30, 19, 15, 26, 16, // 29
        30, 5, 115, 10, 116,  28, 19, 47, 10, 48,  30, 15, 24, 25, 25,  30, 23, 15, 25, 16, // 30
        30, 13, 115, 3, 116,  28, 2, 46, 29, 47,  30, 42, 24, 1, 25,  30, 23, 15, 28, 16, // 31
        30, 17, 115, 0, 0,  28, 10, 46, 23, 47,  30, 10, 24, 35, 25,  30, 19, 15, 35, 16, // 32
        30, 17, 115, 1, 116,  28, 14, 46, 21, 47,  30, 29, 24, 19, 25,  30, 11, 15, 46, 16, // 33
        30, 13, 115, 6, 116,  28, 14, 46, 23, 47,  30, 44, 24, 7, 25,  30, 59, 16, 1, 17, // 34
        30, 12, 121, 7, 122,  28, 12, 47, 26, 48,  30, 39, 24, 14, 25,  30, 22, 15, 41, 16, // 35
        30, 6, 121, 14, 122,  28, 6, 47, 34, 48,  30, 46, 24, 10, 25,  30, 2, 15, 64, 16, // 36
        30, 17, 122, 4, 123,  28, 29, 46, 14, 47,  30, 49, 24, 10, 25,  30, 24, 15, 46, 16, // 37
        30, 4, 122, 18, 123,  28, 13, 46, 32, 47,  30, 48, 24, 14, 25,  30, 42, 15, 32, 16, // 38
        30, 20, 117, 4, 118,  28, 40, 47, 7, 48,  30, 43, 24, 22, 25,  30, 10, 15, 67, 16, // 39
        30, 19, 118, 6, 119,  28, 18, 47, 31, 48,  30, 34, 24, 34, 25,  30, 20, 15, 61, 16, // 40
    ];

    /// <summary>The blocks of a version at an error correction level.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The version is not between 1 and 40, or the level is not one of the four.</exception>
    internal static QrBlockLayout Blocks(int version, QrErrorCorrection level)
    {
        CheckVersion(version);
        if ((uint)level >= Levels)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The error correction level must be Low, Medium, Quartile or High.");
        }

        var row = BlockTable.Slice((((version - 1) * Levels) + (int)level) * Fields, Fields);
        return new QrBlockLayout(row[0], row[1], row[2], row[3], row[4]);
    }

    /// <summary>The coordinates of the alignment pattern centers of a version; version 1 has none.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not between 1 and 40.</exception>
    internal static ReadOnlySpan<byte> AlignmentCenters(int version)
    {
        CheckVersion(version);
        return Alignment[version - 1];
    }

    /// <summary>The zero bits that follow the codewords of a version, which do not fill a codeword of their own.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not between 1 and 40.</exception>
    internal static int RemainderBits(int version)
    {
        CheckVersion(version);
        return version switch
        {
            1 => 0,
            <= 6 => 7,
            <= 13 => 0,
            <= 20 => 3,
            <= 27 => 4,
            <= 34 => 3,
            _ => 0,
        };
    }

    /// <summary>The bits of the character count that follows the mode indicator of a segment.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not between 1 and 40.</exception>
    internal static int CharacterCountBits(QrMode mode, int version)
    {
        CheckVersion(version);
        var (numeric, alphanumeric, bytes) = version switch
        {
            <= 9 => (10, 9, 8),
            <= 26 => (12, 11, 16),
            _ => (14, 13, 16),
        };

        return mode switch
        {
            QrMode.Numeric => numeric,
            QrMode.Alphanumeric => alphanumeric,
            _ => bytes,
        };
    }

    /// <summary>The value of a byte in alphanumeric mode, 0 to 44, or -1 when that mode cannot hold it.</summary>
    internal static int AlphanumericValue(byte value) => "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:"u8.IndexOf(value);

    private static void CheckVersion(int version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(version, MaxVersion);
    }
}
