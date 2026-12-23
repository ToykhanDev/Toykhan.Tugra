namespace Toykhan.Tugra;

/// <summary>
/// How a code is written as PNG. The values are checked when a code is written; no side of the image may be above 16384 pixels.
/// </summary>
public sealed record PngOptions
{
    /// <summary>The pixels of a side of a module, 1 or more, 10 unless set.</summary>
    public int ModulePixels { get; init; } = 10;

    /// <summary>
    /// The modules left blank at each side, 0 or more; null, which is the default, for the standard of the code: 4 on all four sides of a QR
    /// code, 10 at the left and the right of a Code 128 barcode, 11 at the left and 7 at the right of an EAN-13 barcode.
    /// </summary>
    public int? QuietZone { get; init; }

    /// <summary>
    /// The height of the bars of a linear barcode in modules, 1 or more; a QR code ignores it. Null, which is the default, is 69 for EAN-13,
    /// and for Code 128 15 percent of the whole width, the quiet zones included, rounded up, and at least 50.
    /// </summary>
    public int? BarHeight { get; init; }

    /// <summary>
    /// The color of the dark modules, black unless set. It may not be transparent or that of the background,
    /// and over an opaque background its red, green and blue may not be those of the background, whatever its alpha.
    /// A pixel of a dark module has this color in place of the background: through a half transparent one the surface that the image is put
    /// on is seen, not <see cref="Background"/>, whereas in the SVG form it is painted over the background.
    /// </summary>
    public CodeColor Foreground { get; init; } = CodeColor.Black;

    /// <summary>The color behind the code, white unless set; its alpha is written, so it may be transparent.</summary>
    public CodeColor Background { get; init; } = CodeColor.White;
}
