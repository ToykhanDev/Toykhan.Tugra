namespace Toykhan.Tugra;

/// <summary>
/// A linear barcode: bars and spaces from left to right, measured in modules, without the quiet zones that have to be left blank at both sides.
/// It does not change after it is made.
/// </summary>
public abstract class LinearBarcode
{
    private protected LinearBarcode(string text, IReadOnlyList<int> widths, int quietZoneLeft, int quietZoneRight)
    {
        Text = text;
        // A copy behind a read-only list, which a cast does not open.
        Widths = Array.AsReadOnly(widths.ToArray());
        ModuleCount = widths.Sum();
        QuietZoneLeft = quietZoneLeft;
        QuietZoneRight = quietZoneRight;
    }

    /// <summary>
    /// What the barcode holds: for <see cref="Code128"/> the text that was encoded, for <see cref="Ean13"/> the 13 digits, the check digit
    /// included.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// The widths in modules of the bars and the spaces, which alternate; the first and the last are bars, and each is 1 to 4.
    /// </summary>
    public IReadOnlyList<int> Widths { get; }

    /// <summary>The modules of the barcode, which is the sum of <see cref="Widths"/>, without the quiet zones.</summary>
    public int ModuleCount { get; }

    /// <summary>The modules to leave blank at the left of the first bar.</summary>
    public int QuietZoneLeft { get; }

    /// <summary>The modules to leave blank at the right of the last bar.</summary>
    public int QuietZoneRight { get; }
}
