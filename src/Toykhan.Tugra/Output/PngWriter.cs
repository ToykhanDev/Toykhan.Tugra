using System.Buffers.Binary;
using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>
/// Writes the image of a code as PNG with a palette of two colors and one bit for a pixel. No chunk holds a time or anything else of the
/// system, and the compressor is the library's own, so that the same code and options give the same bytes everywhere.
/// </summary>
internal static class PngWriter
{
    // The most pixels of a side.
    private const int MostPixels = 16384;

    // The filter types that are used: a row as it is, and a row as its difference from the row above.
    private const byte None = 0;
    private const byte Up = 2;

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The PNG of a QR code.</summary>
    internal static byte[] Write(QrCode code, PngOptions? options)
    {
        options = Checked(options);

        return Write(ModuleImage.WithOptions(code, options.QuietZone), options);
    }

    /// <summary>The PNG of a linear barcode.</summary>
    internal static byte[] Write(LinearBarcode code, PngOptions? options)
    {
        options = Checked(options);

        return Write(ModuleImage.WithOptions(code, options.QuietZone, options.BarHeight), options);
    }

    // The options to use, with the checks that need no image.
    private static PngOptions Checked(PngOptions? options)
    {
        options ??= new PngOptions();
        OutputChecks.Colors(options.Foreground, options.Background);
        if (options.ModulePixels < 1)
        {
            throw OutputChecks.OutOfRange(options.ModulePixels, "ModulePixels must be 1 or more.");
        }

        return options;
    }

    private static byte[] Write(ModuleImage image, PngOptions options)
    {
        // In long: the pixels of a large image with large modules do not fit an int.
        var width = (long)image.Width * options.ModulePixels;
        var height = (long)image.Height * options.ModulePixels;
        if (width > MostPixels || height > MostPixels)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture,
                $"The image would be {width} \U000000D7 {height} pixels; the limit is {MostPixels} on each side.");
            throw new ArgumentException(message, nameof(options));
        }

        // Width, height, one bit, a palette, and then deflate, filter method 0 and no interlacing, which are all 0.
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, (int)width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], (int)height);
        header[8] = 1;
        header[9] = 3;

        var foreground = options.Foreground;
        var background = options.Background;

        using var png = new MemoryStream();
        png.Write(Signature);
        WriteChunk(png, "IHDR"u8, header);
        // Entry 0 is the background and entry 1 the foreground.
        WriteChunk(png, "PLTE"u8, [background.R, background.G, background.B, foreground.R, foreground.G, foreground.B]);
        if (background.A != 255 || foreground.A != 255)
        {
            WriteChunk(png, "tRNS"u8, [background.A, foreground.A]);
        }

        WriteChunk(png, "IDAT"u8, Deflater.Compress(Scanlines(image, options.ModulePixels, (int)width, (int)height)));
        WriteChunk(png, "IEND"u8, []);

        return png.ToArray();
    }

    // The rows of pixels, each with its filter type in front. A row that is the same as the one above is written as no difference from it,
    // which is a run of zeros. The bits of the last byte that no pixel takes stay 0.
    private static byte[] Scanlines(ModuleImage image, int modulePixels, int width, int height)
    {
        var length = 1 + ((width + 7) / 8);
        var lines = new byte[height * length];
        var line = 0;
        for (var y = 0; y < image.Height; y++)
        {
            var repeats = modulePixels;
            if (y == 0 || !image.RowEquals(y - 1, y))
            {
                lines[line] = None;
                Paint(image, y, modulePixels, lines.AsSpan(line + 1, length - 1));
                line += length;
                repeats--;
            }

            for (var i = 0; i < repeats; i++)
            {
                lines[line] = Up;
                line += length;
            }
        }

        return lines;
    }

    // Sets the bits of the dark pixels of a row of modules; the leftmost pixel is the highest bit of the first byte.
    private static void Paint(ModuleImage image, int y, int modulePixels, Span<byte> row)
    {
        for (var x = 0; x < image.Width; x++)
        {
            if (!image.IsDark(x, y))
            {
                continue;
            }

            var end = (x + 1) * modulePixels;
            for (var pixel = x * modulePixels; pixel < end; pixel++)
            {
                row[pixel >> 3] |= (byte)(0x80 >> (pixel & 7));
            }
        }
    }

    // The length of the data, the type, the data, and the CRC of the type and the data.
    private static void WriteChunk(Stream png, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var typeAndData = new byte[type.Length + data.Length];
        type.CopyTo(typeAndData);
        data.CopyTo(typeAndData.AsSpan(type.Length));

        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        png.Write(typeAndData);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32.Compute(typeAndData));
        png.Write(number);
    }
}
