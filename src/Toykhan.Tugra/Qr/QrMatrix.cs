using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>
/// The modules of a symbol, dark or light, without the quiet zone. A module is addressed by its column and its row, from (0,0) at the top left.
/// The function modules, which hold the patterns and the descriptions of the symbol, are fixed by the version; all others hold codewords.
/// </summary>
internal sealed class QrMatrix
{
    // The column of the vertical timing pattern, which is also the row of the horizontal one.
    private const int Timing = 6;

    // The row and column of the format bits next to the top left finder.
    private const int FormatLine = 8;

    private readonly bool[,] _modules;

    // Set up by the constructor and not changed after it, so that clones share it.
    private readonly bool[,] _function;

    /// <summary>A symbol with the function patterns of its version, light data modules and light areas reserved for the format and version.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not between 1 and 40.</exception>
    internal QrMatrix(int version)
    {
        var centers = QrTables.AlignmentCenters(version);
        Version = version;
        Size = 17 + (4 * version);
        _modules = new bool[Size, Size];
        _function = new bool[Size, Size];

        // The finders and alignment patterns are drawn over the timing patterns: where they meet, they agree.
        DrawTiming();
        DrawFinder(3, 3);
        DrawFinder(Size - 4, 3);
        DrawFinder(3, Size - 4);
        DrawAlignment(centers);
        ReserveFormat();
        ReserveVersion();
        DataModuleCount = CountDataModules();
    }

    private QrMatrix(QrMatrix source)
    {
        Version = source.Version;
        Size = source.Size;
        DataModuleCount = source.DataModuleCount;
        _modules = (bool[,])source._modules.Clone();
        _function = source._function;
    }

    /// <summary>The version of the symbol, 1 to 40.</summary>
    internal int Version { get; }

    /// <summary>The modules of a side of the symbol.</summary>
    internal int Size { get; }

    /// <summary>The modules that hold codewords and remainder bits.</summary>
    internal int DataModuleCount { get; }

    /// <summary>Whether a module is dark. Setting it does not change whether it is a function module.</summary>
    internal bool this[int x, int y]
    {
        get => _modules[x, y];
        set => _modules[x, y] = value;
    }

    /// <summary>Whether a module belongs to a function pattern or to an area reserved for the format or version.</summary>
    internal bool IsFunction(int x, int y) => _function[x, y];

    /// <summary>
    /// Writes the codewords to the data modules, the highest bit of each first: in pairs of columns from the right edge, up one pair and down
    /// the next. The modules that are left over are the remainder bits, which stay light.
    /// </summary>
    /// <exception cref="ArgumentException">The number of codewords is not the one of the version.</exception>
    internal void Place(byte[] codewords)
    {
        // The total is the same at every level.
        var total = QrTables.Blocks(Version, QrErrorCorrection.Low).TotalCodewords;
        if (codewords.Length != total)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Version {Version} has {total} codewords, not {codewords.Length}.");
            throw new ArgumentException(message, nameof(codewords));
        }

        var bit = 0;
        var upward = true;
        for (var right = Size - 1; right > 0; right -= 2)
        {
            // The vertical timing pattern is no half of a pair: the pairs left of it are one column further left.
            if (right == Timing)
            {
                right--;
            }

            for (var step = 0; step < Size; step++)
            {
                var y = upward ? Size - 1 - step : step;
                for (var x = right; x >= right - 1; x--)
                {
                    if (!_function[x, y])
                    {
                        _modules[x, y] = bit < 8 * codewords.Length && (codewords[bit / 8] & (0x80 >> (bit % 8))) != 0;
                        bit++;
                    }
                }
            }

            upward = !upward;
        }
    }

    /// <summary>Flips the data modules that a mask selects; applying the same mask again takes it off.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mask"/> is not between 0 and 7.</exception>
    internal void ApplyMask(int mask)
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                // The mask is asked first, so that one out of range is refused before any module is flipped.
                if (QrMask.Flips(mask, x, y) && !_function[x, y])
                {
                    _modules[x, y] = !_modules[x, y];
                }
            }
        }
    }

    /// <summary>Draws the format of a level and a mask, once around the top left finder and once beside the other two.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The level is not one of the four, or the mask is not between 0 and 7.</exception>
    internal void DrawFormat(QrErrorCorrection level, int mask)
    {
        var format = QrFormatInfo.Format(level, mask);

        // Bit 14 is the highest. The first copy runs right along row 8 and then up column 8, stepping over the timing patterns; the second
        // runs up column 8 from the bottom edge and then right along row 8 to the right edge.
        for (var bit = 0; bit < 15; bit++)
        {
            var dark = (format & (1 << bit)) != 0;

            if (bit >= 8)
            {
                var x = 14 - bit;
                _modules[x < Timing ? x : x + 1, FormatLine] = dark;
                _modules[FormatLine, Size - 15 + bit] = dark;
            }
            else
            {
                _modules[FormatLine, bit < Timing ? bit : bit + 1] = dark;
                _modules[Size - 1 - bit, FormatLine] = dark;
            }
        }
    }

    /// <summary>Draws the two copies of the version string; a symbol below version 7 has none.</summary>
    internal void DrawVersion()
    {
        if (Version < 7)
        {
            return;
        }

        var version = QrFormatInfo.Version(Version);
        for (var bit = 0; bit < 18; bit++)
        {
            var dark = (version & (1 << bit)) != 0;
            var (near, far) = (bit / 3, Size - 11 + (bit % 3));
            _modules[near, far] = dark;
            _modules[far, near] = dark;
        }
    }

    /// <summary>A copy whose modules can be changed without changing these.</summary>
    internal QrMatrix Clone() => new(this);

    private void Set(int x, int y, bool dark)
    {
        _modules[x, y] = dark;
        _function[x, y] = true;
    }

    // Alternating modules, dark at the even positions; the finders take their ends.
    private void DrawTiming()
    {
        for (var i = 0; i < Size; i++)
        {
            Set(i, Timing, i % 2 == 0);
            Set(Timing, i, i % 2 == 0);
        }
    }

    // A dark square of 3 by 3 modules, a light ring, a dark ring and the light separator, as far as it is inside the symbol.
    private void DrawFinder(int centerX, int centerY)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                var (x, y) = (centerX + dx, centerY + dy);
                if (x >= 0 && x < Size && y >= 0 && y < Size)
                {
                    var ring = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    Set(x, y, ring != 2 && ring != 4);
                }
            }
        }
    }

    // At every pair of centers except the three where a finder is: a dark module, a light ring and a dark ring.
    private void DrawAlignment(ReadOnlySpan<byte> centers)
    {
        var last = centers.Length - 1;
        for (var row = 0; row <= last; row++)
        {
            for (var column = 0; column <= last; column++)
            {
                if ((row == 0 && (column == 0 || column == last)) || (row == last && column == 0))
                {
                    continue;
                }

                for (var dy = -2; dy <= 2; dy++)
                {
                    for (var dx = -2; dx <= 2; dx++)
                    {
                        Set(centers[column] + dx, centers[row] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                    }
                }
            }
        }
    }

    // The modules of the two copies of the format, light until it is drawn, and the module below the first column of them, which is always dark.
    private void ReserveFormat()
    {
        for (var i = 0; i <= FormatLine; i++)
        {
            // The timing patterns cross both lines.
            if (i != Timing)
            {
                Set(i, FormatLine, false);
                Set(FormatLine, i, false);
            }
        }

        for (var i = 0; i < 8; i++)
        {
            Set(Size - 1 - i, FormatLine, false);
            Set(FormatLine, Size - 1 - i, false);
        }

        Set(FormatLine, Size - 8, true);
    }

    // Six by three modules above the bottom left finder, and the same transposed left of the top right one.
    private void ReserveVersion()
    {
        if (Version < 7)
        {
            return;
        }

        for (var i = 0; i < 18; i++)
        {
            var (near, far) = (i / 3, Size - 11 + (i % 3));
            Set(near, far, false);
            Set(far, near, false);
        }
    }

    private int CountDataModules()
    {
        var count = 0;
        foreach (var function in _function)
        {
            count += function ? 0 : 1;
        }

        return count;
    }
}
