namespace Toykhan.Tugra;

/// <summary>How a code is written as SVG. The values are checked when a code is written.</summary>
public sealed record SvgOptions
{
    /// <summary>
    /// The modules left blank at each side, 0 or more; null, which is the default, for the standard of the code: 4 on all four sides of a QR
    /// code, 10 at the left and the right of a Code 128 barcode, 11 at the left and 7 at the right of an EAN-13 barcode.
    /// </summary>
    public int? QuietZone { get; init; }

    /// <summary>
    /// The size of a module in <see cref="Unit"/>, above 0; with it the image has a width and a height, which are written with at most four
    /// decimals and have to be finite and at least 0.0001. Null, which is the default, leaves them out, so that the image takes the size of
    /// the place where it is shown.
    /// </summary>
    public double? ModuleSize { get; init; }

    /// <summary>The unit of the width and the height, <see cref="SvgUnit.Millimetre"/> unless set.</summary>
    public SvgUnit Unit { get; init; } = SvgUnit.Millimetre;

    /// <summary>
    /// The height of the bars of a linear barcode in modules, 1 or more; a QR code ignores it. Null, which is the default, is 69 for EAN-13,
    /// and for Code 128 15 percent of the whole width, the quiet zones included, rounded up, and at least 50.
    /// </summary>
    public int? BarHeight { get; init; }

    /// <summary>
    /// The color of the dark modules, black unless set. It may not be transparent or that of the background,
    /// and over an opaque background its red, green and blue may not be those of the background, whatever its alpha.
    /// </summary>
    public CodeColor Foreground { get; init; } = CodeColor.Black;

    /// <summary>The color behind the code, white unless set. A transparent one, of alpha 0, is not drawn.</summary>
    public CodeColor Background { get; init; } = CodeColor.White;
}
