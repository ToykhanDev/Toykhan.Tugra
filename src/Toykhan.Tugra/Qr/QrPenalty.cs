namespace Toykhan.Tugra;

/// <summary>
/// The four penalty rules by which the masks of a symbol are compared: each counts a feature that makes a symbol harder to read, over the
/// whole symbol and without the quiet zone. The mask with the lowest sum is used.
/// </summary>
internal static class QrPenalty
{
    // Rule 1: a run of five modules of one color scores three, and each further module of it one more.
    private const int ShortestRun = 5;
    private const int RunScore = 3;

    // Rule 2: each 2 by 2 block of one color.
    private const int BlockScore = 3;

    // Rule 3: the dark and light modules of a finder, 1:1:3:1:1, with four light modules after or before them; the first module of a pattern
    // is its highest bit.
    private const int FinderScore = 40;
    private const int PatternLength = 11;
    private const int PatternBits = (1 << PatternLength) - 1;
    private const int LightAfter = 0b1011101_0000;
    private const int LightBefore = 0b0000_1011101;

    /// <summary>The sum of the four rules.</summary>
    internal static int Score(QrMatrix matrix) => Rule1(matrix) + Rule2(matrix) + Rule3(matrix) + Rule4(matrix);

    /// <summary>The runs of five or more modules of one color in the rows and the columns.</summary>
    internal static int Rule1(QrMatrix matrix) => RunPenalty(matrix, vertical: false) + RunPenalty(matrix, vertical: true);

    /// <summary>The part of rule 1 that the rows, or with <paramref name="vertical"/> the columns, make up.</summary>
    internal static int RunPenalty(QrMatrix matrix, bool vertical)
    {
        var score = 0;
        for (var line = 0; line < matrix.Size; line++)
        {
            var color = false;
            var length = 0;
            for (var i = 0; i < matrix.Size; i++)
            {
                var dark = vertical ? matrix[line, i] : matrix[i, line];
                length = i > 0 && dark == color ? length + 1 : 1;
                color = dark;

                if (length >= ShortestRun)
                {
                    score += length == ShortestRun ? RunScore : 1;
                }
            }
        }

        return score;
    }

    /// <summary>The 2 by 2 blocks of one color; blocks that overlap count each.</summary>
    internal static int Rule2(QrMatrix matrix)
    {
        var score = 0;
        for (var y = 1; y < matrix.Size; y++)
        {
            for (var x = 1; x < matrix.Size; x++)
            {
                var dark = matrix[x, y];
                if (matrix[x - 1, y] == dark && matrix[x, y - 1] == dark && matrix[x - 1, y - 1] == dark)
                {
                    score += BlockScore;
                }
            }
        }

        return score;
    }

    /// <summary>The patterns in the rows and the columns that look like a finder and lie inside the symbol.</summary>
    internal static int Rule3(QrMatrix matrix)
    {
        var score = 0;
        for (var line = 0; line < matrix.Size; line++)
        {
            // The last eleven modules of the row and of the column.
            var row = 0;
            var column = 0;
            for (var i = 0; i < matrix.Size; i++)
            {
                row = ((row << 1) | (matrix[i, line] ? 1 : 0)) & PatternBits;
                column = ((column << 1) | (matrix[line, i] ? 1 : 0)) & PatternBits;

                if (i >= PatternLength - 1)
                {
                    score += row is LightAfter or LightBefore ? FinderScore : 0;
                    score += column is LightAfter or LightBefore ? FinderScore : 0;
                }
            }
        }

        return score;
    }

    /// <summary>The distance of the share of dark modules from one half.</summary>
    internal static int Rule4(QrMatrix matrix)
    {
        var dark = 0;
        for (var y = 0; y < matrix.Size; y++)
        {
            for (var x = 0; x < matrix.Size; x++)
            {
                dark += matrix[x, y] ? 1 : 0;
            }
        }

        return Balance(dark, matrix.Size * matrix.Size);
    }

    /// <summary>Rule 4 for a number of dark modules: ten for every full five percent that their share is away from one half.</summary>
    internal static int Balance(int dark, int total) => 10 * (Math.Abs((20 * dark) - (10 * total)) / total);
}
