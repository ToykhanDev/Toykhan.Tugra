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

    /// <summary>Writes the barcode as an SVG image, its quiet zones included.</summary>
    /// <param name="options">How to write it; null for the defaults of <see cref="SvgOptions"/>.</param>
    /// <returns>The SVG document, with lines that end with a line feed.</returns>
    /// <exception cref="ArgumentException">The foreground is transparent or has the color of the background.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public string ToSvg(SvgOptions? options = null) => SvgWriter.Write(this, options);

    /// <summary>
    /// Writes the barcode to a stream as the SVG image of <see cref="ToSvg"/>, in UTF-8 without a byte order mark. The stream is left open.
    /// </summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="options">How to write it; null for the defaults of <see cref="SvgOptions"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The stream cannot be written to, or the foreground is transparent or has the color of the background.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public void WriteSvg(Stream stream, SvgOptions? options = null)
    {
        OutputChecks.WritableStream(stream);
        SvgWriter.WriteTo(stream, ToSvg(options));
    }

    /// <summary>
    /// Writes the barcode as a PNG image, its quiet zones included. The same barcode and options give the same bytes on every system.
    /// </summary>
    /// <param name="options">How to write it; null for the defaults of <see cref="PngOptions"/>.</param>
    /// <returns>The bytes of the PNG file.</returns>
    /// <exception cref="ArgumentException">
    /// The foreground is transparent or has the color of the background, or a side of the image would be above 16384 pixels.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public byte[] ToPng(PngOptions? options = null) => PngWriter.Write(this, options);

    /// <summary>Writes the barcode to a stream as the PNG image of <see cref="ToPng"/>. The stream is left open.</summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="options">How to write it; null for the defaults of <see cref="PngOptions"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The stream cannot be written to, the foreground is transparent or has the color of the background,
    /// or a side of the image would be above 16384 pixels.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public void WritePng(Stream stream, PngOptions? options = null)
    {
        OutputChecks.WritableStream(stream);
        var png = ToPng(options);
        stream.Write(png, 0, png.Length);
    }
}
