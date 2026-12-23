namespace Toykhan.Tugra;

/// <summary>
/// A code as it is written out: a grid of dark and light modules with the quiet zones in it. A QR code has them on all four sides; a linear
/// barcode has them at the left and the right, and all its rows are the same.
/// </summary>
internal sealed class ModuleImage
{
    private const int QrQuietZone = 4;
    private const int Ean13BarHeight = 69;
    private const int LeastCode128BarHeight = 50;

    // The dark modules inside the quiet zones: the columns and rows of a QR code, or the one row of a barcode.
    private readonly Func<int, int, bool> _content;
    private readonly int _contentWidth;
    private readonly int _contentHeight;
    private readonly int _left;
    private readonly int _top;

    // All rows of a barcode are its bars, which need no comparing: there may be a hundred thousand of them, each very wide.
    private readonly bool _rowsAlike;

    private ModuleImage(
        Func<int, int, bool> content, int contentWidth, int contentHeight, int left, int top, int width, int height, bool rowsAlike = false)
    {
        _content = content;
        _contentWidth = contentWidth;
        _contentHeight = contentHeight;
        _left = left;
        _top = top;
        _rowsAlike = rowsAlike;
        Width = width;
        Height = height;
    }

    /// <summary>The modules from left to right.</summary>
    internal int Width { get; }

    /// <summary>The modules from top to bottom.</summary>
    internal int Height { get; }

    /// <summary>
    /// The columns and rows inside the quiet zones, from <c>Left</c> and <c>Top</c> up to but not including <c>Right</c> and <c>Bottom</c>.
    /// No module outside them is dark, so there is nothing to write there, however wide the quiet zones are.
    /// </summary>
    internal (int Left, int Top, int Right, int Bottom) Content => (_left, _top, _left + _contentWidth, _top + _contentHeight);

    /// <summary>The image of a QR code with a quiet zone on every side.</summary>
    internal static ModuleImage Of(QrCode code, int quietZone)
    {
        var side = OutputChecks.Width(code.Size, quietZone, quietZone);

        return new ModuleImage((x, y) => code.Matrix[x, y], code.Size, code.Size, quietZone, quietZone, side, side);
    }

    /// <summary>The image of a barcode: bars of a height, with a quiet zone at the left and at the right and none above or below.</summary>
    internal static ModuleImage Of(LinearBarcode code, int quietLeft, int quietRight, int barHeight)
    {
        var width = OutputChecks.Width(code.ModuleCount, quietLeft, quietRight);

        var bars = new bool[code.ModuleCount];
        var start = 0;
        for (var i = 0; i < code.Widths.Count; i++)
        {
            bars.AsSpan(start, code.Widths[i]).Fill(i % 2 == 0);
            start += code.Widths[i];
        }

        return new ModuleImage((x, _) => bars[x], bars.Length, barHeight, quietLeft, 0, width, barHeight, rowsAlike: true);
    }

    /// <summary>The image of a QR code with the quiet zone of the options, or the standard one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The quiet zone is out of its range.</exception>
    internal static ModuleImage WithOptions(QrCode code, int? quietZone)
    {
        OutputChecks.QuietZone(quietZone);

        return Of(code, quietZone ?? QrQuietZone);
    }

    /// <summary>The image of a barcode with the quiet zones and the bar height of the options, or the standard ones.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The quiet zone or the bar height is out of its range.</exception>
    internal static ModuleImage WithOptions(LinearBarcode code, int? quietZone, int? barHeight)
    {
        OutputChecks.QuietZone(quietZone);
        OutputChecks.BarHeight(barHeight);

        var left = quietZone ?? code.QuietZoneLeft;
        var right = quietZone ?? code.QuietZoneRight;
        var height = barHeight ?? DefaultBarHeight(code, OutputChecks.Width(code.ModuleCount, left, right));

        return Of(code, left, right, height);
    }

    /// <summary>Whether the module in a column and a row of the image is dark; a module of a quiet zone is not.</summary>
    internal bool IsDark(int x, int y)
    {
        var column = x - _left;
        var row = y - _top;

        return column >= 0 && column < _contentWidth && row >= 0 && row < _contentHeight && _content(column, row);
    }

    /// <summary>Whether two rows have the same modules.</summary>
    internal bool RowEquals(int y1, int y2)
    {
        if (_rowsAlike)
        {
            return true;
        }

        // The quiet zones at the sides are alike in every row.
        for (var x = _left; x < _left + _contentWidth; x++)
        {
            if (IsDark(x, y1) != IsDark(x, y2))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The row below a group of rows that are alike and start at a row of the content: at most the bottom of the content.</summary>
    internal int GroupEnd(int top)
    {
        // All rows of a barcode are alike, and there may be two thousand million of them: they are not walked.
        if (_rowsAlike)
        {
            return Content.Bottom;
        }

        var bottom = top + 1;
        while (bottom < Content.Bottom && RowEquals(top, bottom))
        {
            bottom++;
        }

        return bottom;
    }

    // 15 percent of the width, rounded up, in whole numbers.
    private static int DefaultBarHeight(LinearBarcode code, int width) =>
        code is Ean13 ? Ean13BarHeight : (int)Math.Max(LeastCode128BarHeight, ((3L * width) + 19) / 20);
}
