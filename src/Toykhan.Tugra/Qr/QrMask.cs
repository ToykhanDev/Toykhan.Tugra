namespace Toykhan.Tugra;

/// <summary>The eight patterns by which the data modules of a symbol may be flipped, so that it has fewer areas that are hard to read.</summary>
internal static class QrMask
{
    /// <summary>The number of masks, which are numbered from 0.</summary>
    internal const int Count = 8;

    /// <summary>Whether a mask flips the module in a column and a row.</summary>
    /// <param name="mask">The mask, 0 to 7.</param>
    /// <param name="x">The column, from 0 at the left.</param>
    /// <param name="y">The row, from 0 at the top.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mask"/> is not between 0 and 7.</exception>
    internal static bool Flips(int mask, int x, int y) => mask switch
    {
        0 => (x + y) % 2 == 0,
        1 => y % 2 == 0,
        2 => x % 3 == 0,
        3 => (x + y) % 3 == 0,
        4 => ((y / 2) + (x / 3)) % 2 == 0,
        5 => ((x * y) % 2) + ((x * y) % 3) == 0,
        6 => (((x * y) % 2) + ((x * y) % 3)) % 2 == 0,
        7 => (((x + y) % 2) + ((x * y) % 3)) % 2 == 0,
        _ => throw new ArgumentOutOfRangeException(nameof(mask), mask, "The mask must be between 0 and 7."),
    };
}
