using System.Globalization;
using System.Text;

namespace Toykhan.Tugra;

/// <summary>
/// A QR code (Model 2): a square of dark and light modules, without the quiet zone of light modules that has to be left around it. It does not
/// change after it is made, and the same input gives the same code on every system.
/// </summary>
public sealed class QrCode
{
    // The most bytes of the byte mode, which version 40 holds at level Low; the numeric and alphanumeric modes hold more characters.
    private const int MostBytes = 2953;

    // Refuses what is not text, instead of writing a replacement character for it.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    internal QrCode(QrMatrix matrix, QrErrorCorrection level, int mask)
    {
        Matrix = matrix;
        ErrorCorrection = level;
        Mask = mask;
    }

    /// <summary>The version, 1 to 40, which sets the size.</summary>
    public int Version => Matrix.Version;

    /// <summary>The error correction level.</summary>
    public QrErrorCorrection ErrorCorrection { get; }

    /// <summary>The mask of the data modules, 0 to 7.</summary>
    public int Mask { get; }

    /// <summary>The modules of a side, without the quiet zone: 21 to 177.</summary>
    public int Size => Matrix.Size;

    /// <summary>The modules of the code; they are not changed.</summary>
    internal QrMatrix Matrix { get; }

    // The two Encode methods have the same optional options; their first parameters tell every call apart.
#pragma warning disable RS0026 // Do not add multiple public overloads with optional parameters
    /// <summary>
    /// Makes the QR code of a text. The text is written as UTF-8, without an ECI header, in the numeric, alphanumeric and byte segments that
    /// take the fewest bits, into the smallest version of the range that holds it.
    /// </summary>
    /// <param name="text">The text, which must not be empty.</param>
    /// <param name="options">How to encode it; null for the defaults of <see cref="QrOptions"/>.</param>
    /// <returns>The code.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The text is empty, has half of a surrogate pair, or does not fit a code of <see cref="QrOptions.MaxVersion"/>; it is never cut.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public static QrCode Encode(string text, QrOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var checkedOptions = Checked(options);

        return EncodeBytes(ToUtf8(Utf8, text), checkedOptions, nameof(text));
    }

    /// <summary>
    /// Makes the QR code of bytes. They are written as they are, without an ECI header; runs of digits and of the alphanumeric characters in
    /// ASCII take the shorter modes.
    /// </summary>
    /// <param name="data">The bytes, at least one; a null array is taken as empty data.</param>
    /// <param name="options">How to encode them; null for the defaults of <see cref="QrOptions"/>.</param>
    /// <returns>The code.</returns>
    /// <exception cref="ArgumentException">The data is empty or does not fit a code of <see cref="QrOptions.MaxVersion"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public static QrCode Encode(ReadOnlySpan<byte> data, QrOptions? options = null) => EncodeBytes(data, Checked(options), nameof(data));
#pragma warning restore RS0026

    /// <summary>Whether the module in a column and a row is dark.</summary>
    /// <param name="x">The column, from 0 at the left to <see cref="Size"/> - 1.</param>
    /// <param name="y">The row, from 0 at the top to <see cref="Size"/> - 1.</param>
    /// <returns>True for a dark module, false for a light one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The module is outside the code.</exception>
    public bool IsDark(int x, int y)
    {
        CheckCoordinate(x, nameof(x));
        CheckCoordinate(y, nameof(y));

        return Matrix[x, y];
    }

    /// <summary>Writes the code as an SVG image, its quiet zones included.</summary>
    /// <param name="options">How to write it; null for the defaults of <see cref="SvgOptions"/>.</param>
    /// <returns>The SVG document, with lines that end with a line feed.</returns>
    /// <exception cref="ArgumentException">The foreground is transparent or has the color of the background.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public string ToSvg(SvgOptions? options = null) => SvgWriter.Write(this, options);

    /// <summary>
    /// Writes the code to a stream as the SVG image of <see cref="ToSvg"/>, in UTF-8 without a byte order mark. The stream is left open.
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
    /// Writes the code as a PNG image, its quiet zones included. The same code and options give the same bytes on every system.
    /// </summary>
    /// <param name="options">How to write it; null for the defaults of <see cref="PngOptions"/>.</param>
    /// <returns>The bytes of the PNG file.</returns>
    /// <exception cref="ArgumentException">
    /// The foreground is transparent or has the color of the background, or a side of the image would be above 16384 pixels.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of its range.</exception>
    public byte[] ToPng(PngOptions? options = null) => PngWriter.Write(this, options);

    /// <summary>Writes the code to a stream as the PNG image of <see cref="ToPng"/>. The stream is left open.</summary>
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

    /// <summary>The text of <see cref="Encode(string, QrOptions?)"/> as bytes of the encoding, which refuses a broken text.</summary>
    /// <exception cref="ArgumentException">The text has half of a surrogate pair, or its bytes do not fit in an array.</exception>
    internal static byte[] ToUtf8(Encoding encoding, string text)
    {
        try
        {
            return encoding.GetBytes(text);
        }
        catch (EncoderFallbackException error)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"The text has an unpaired surrogate at index {error.Index}.");
            throw new ArgumentException(message, nameof(text), error);
        }
        catch (ArgumentException error)
        {
            // The framework names no parameter of ours when the number of bytes passes the length of an array.
            var message = string.Create(
                CultureInfo.InvariantCulture,
                $"The text of {text.Length} characters is too long: its UTF-8 form does not fit in an array, and a QR code holds at most "
                + $"{MostBytes} bytes in byte mode.");
            throw new ArgumentException(message, nameof(text), error);
        }
    }

    // The options have been checked; the name is that of the parameter of the public method that has the data.
    private static QrCode EncodeBytes(ReadOnlySpan<byte> data, QrOptions options, string paramName)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentException($"The {paramName} is empty; a QR code needs at least one byte.", paramName);
        }

        var level = options.ErrorCorrection;
        var (version, segments) = QrDataEncoder.Choose(data, level, options.MinVersion, options.MaxVersion, paramName);

        return QrEncoder.Encode(data, segments, level, version, options.Mask);
    }

    // The options to use: the given ones, or the defaults, with every value in its range.
    private static QrOptions Checked(QrOptions? options)
    {
        options ??= new QrOptions();
        if (options.ErrorCorrection is < QrErrorCorrection.Low or > QrErrorCorrection.High)
        {
            throw OutOfRange(options.ErrorCorrection, $"ErrorCorrection must be Low, Medium, Quartile or High.");
        }

        if (options.MinVersion is < 1 or > QrTables.MaxVersion)
        {
            throw OutOfRange(options.MinVersion, $"MinVersion must be between 1 and {QrTables.MaxVersion}.");
        }

        if (options.MaxVersion is < 1 or > QrTables.MaxVersion)
        {
            throw OutOfRange(options.MaxVersion, $"MaxVersion must be between 1 and {QrTables.MaxVersion}.");
        }

        if (options.MinVersion > options.MaxVersion)
        {
            throw OutOfRange(options.MinVersion, $"MinVersion {options.MinVersion} is above MaxVersion {options.MaxVersion}.");
        }

        if (options.Mask is < 0 or >= QrMask.Count)
        {
            throw OutOfRange(options.Mask, $"Mask must be between 0 and {QrMask.Count - 1}, or null.");
        }

        return options;
    }

    // The parameter is that of both Encode methods.
    private static ArgumentOutOfRangeException OutOfRange(object value, FormattableString message) =>
        new("options", value, FormattableString.Invariant(message));

    private void CheckCoordinate(int value, string paramName)
    {
        if (value < 0 || value >= Size)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"{paramName} must be between 0 and {Size - 1}.");
            throw new ArgumentOutOfRangeException(paramName, value, message);
        }
    }
}
