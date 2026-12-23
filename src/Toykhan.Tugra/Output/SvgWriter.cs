using System.Globalization;
using System.Text;

namespace Toykhan.Tugra;

/// <summary>Writes the image of a code as SVG: one rectangle behind, and one path of rectangles for the dark modules.</summary>
internal static class SvgWriter
{
    // Every line ends with a line feed on every system.
    private const char NewLine = '\n';

    /// <summary>The SVG of a QR code.</summary>
    internal static string Write(QrCode code, SvgOptions? options)
    {
        options ??= new SvgOptions();
        OutputChecks.Colors(options.Foreground, options.Background);

        return Write(ModuleImage.WithOptions(code, options.QuietZone), options);
    }

    /// <summary>The SVG of a linear barcode.</summary>
    internal static string Write(LinearBarcode code, SvgOptions? options)
    {
        options ??= new SvgOptions();
        OutputChecks.Colors(options.Foreground, options.Background);

        return Write(ModuleImage.WithOptions(code, options.QuietZone, options.BarHeight), options);
    }

    /// <summary>Writes an SVG text to a stream as UTF-8 without a byte order mark; the stream is left open.</summary>
    internal static void WriteTo(Stream stream, string svg)
    {
        var bytes = Encoding.UTF8.GetBytes(svg);
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Refuses a stream that nothing can be written to, before the SVG is made.</summary>
    internal static void Check(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite)
        {
            throw new ArgumentException("The stream cannot be written to.", nameof(stream));
        }
    }

    private static string Write(ModuleImage image, SvgOptions options)
    {
        var unit = options.Unit switch
        {
            SvgUnit.Pixel => "px",
            SvgUnit.Point => "pt",
            SvgUnit.Millimetre => "mm",
            SvgUnit.Centimetre => "cm",
            SvgUnit.Inch => "in",
            _ => throw OutputChecks.OutOfRange(options.Unit, "Unit must be Pixel, Point, Millimetre, Centimetre or Inch."),
        };

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {image.Width} {image.Height}\"");
        if (options.ModuleSize is double moduleSize)
        {
            var width = Length(image.Width, moduleSize);
            var height = Length(image.Height, moduleSize);
            svg.Append(CultureInfo.InvariantCulture, $" width=\"{width}{unit}\" height=\"{height}{unit}\"");
        }

        svg.Append('>').Append(NewLine);

        if (options.Background.A != 0)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<rect width=\"{image.Width}\" height=\"{image.Height}\"");
            AppendFill(svg, options.Background);
            svg.Append("/>").Append(NewLine);
        }

        svg.Append("<path d=\"");
        AppendRectangles(svg, image);
        svg.Append('"');
        AppendFill(svg, options.Foreground);
        svg.Append("/>").Append(NewLine).Append("</svg>").Append(NewLine);

        return svg.ToString();
    }

    // A width or a height in the unit. One that would be written as nothing or as no number gives an image that cannot be seen.
    private static string Length(int modules, double moduleSize)
    {
        var length = modules * moduleSize;
        var text = double.IsFinite(length) && length > 0 ? Number(length) : "0";

        return text == "0"
            ? throw OutputChecks.OutOfRange(
                moduleSize, "ModuleSize must be a positive number that gives a finite size of at least 0.0001, or null.")
            : text;
    }

    // At most four decimals, and no trailing zeros.
    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static void AppendFill(StringBuilder svg, CodeColor color)
    {
        svg.Append(CultureInfo.InvariantCulture, $" fill=\"#{color.R:X2}{color.G:X2}{color.B:X2}\"");
        if (color.A != 255)
        {
            svg.Append(CultureInfo.InvariantCulture, $" fill-opacity=\"{Number(color.A / 255.0)}\"");
        }
    }

    // Rows that repeat are one group, and each run of dark modules of a group is one rectangle: a bar of a barcode is one rectangle, and no
    // lines show between modules that touch. The quiet zones are not gone through: they may be some two thousand million modules wide.
    private static void AppendRectangles(StringBuilder svg, ModuleImage image)
    {
        var content = image.Content;
        var top = content.Top;
        while (top < content.Bottom)
        {
            var bottom = top + 1;
            while (bottom < content.Bottom && image.RowEquals(top, bottom))
            {
                bottom++;
            }

            var x = content.Left;
            while (x < content.Right)
            {
                if (!image.IsDark(x, top))
                {
                    x++;
                    continue;
                }

                var left = x;
                while (x < content.Right && image.IsDark(x, top))
                {
                    x++;
                }

                svg.Append(CultureInfo.InvariantCulture, $"M{left} {top}h{x - left}v{bottom - top}h-{x - left}z");
            }

            top = bottom;
        }
    }
}
