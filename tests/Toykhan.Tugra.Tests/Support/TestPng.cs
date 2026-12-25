using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Toykhan.Tugra.Tests;

// Reads the PNG files of the tests as the specification says, with no code of the library: only its type of a color is used for the palette.
internal static class TestPng
{
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // The luminance is one byte for each pixel, row by row: 0 is black and 255 white. A color that is not opaque is seen over white.
    internal static (int Width, int Height, CodeColor[] Palette, byte[] Luminance) Read(byte[] png)
    {
        var chunks = Chunks(png);
        var header = chunks.Single(chunk => chunk.Type == "IHDR").Data;
        var width = BinaryPrimitives.ReadInt32BigEndian(header);
        var height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4));
        // Only what is read here: one bit for a pixel, a palette, no interlacing.
        Require(header.AsSpan(8).SequenceEqual((byte[])[1, 3, 0, 0, 0]), "The header is not that of an image with a palette of one bit.");

        var colors = chunks.Single(chunk => chunk.Type == "PLTE").Data;
        var alphas = chunks.SingleOrDefault(chunk => chunk.Type == "tRNS").Data ?? [];
        var palette = new CodeColor[colors.Length / 3];
        for (var i = 0; i < palette.Length; i++)
        {
            palette[i] = new CodeColor(colors[3 * i], colors[(3 * i) + 1], colors[(3 * i) + 2], i < alphas.Length ? alphas[i] : (byte)255);
        }

        var stride = (width + 7) / 8;
        var lines = Scanlines(png);
        Require(lines.Length == (long)height * (stride + 1), "The image data does not have the length of the image.");

        var luminance = new byte[width * height];
        var above = new byte[stride];
        for (var y = 0; y < height; y++)
        {
            var start = y * (stride + 1);
            var row = Unfiltered(lines[start], lines.AsSpan(start + 1, stride), above);
            for (var x = 0; x < width; x++)
            {
                var color = palette[(row[x / 8] >> (7 - (x % 8))) & 1];
                var gray = ((299 * color.R) + (587 * color.G) + (114 * color.B)) / 1000;
                luminance[(y * width) + x] = (byte)(((gray * color.A) + (255 * (255 - color.A))) / 255);
            }

            above = row;
        }

        return (width, height, palette, luminance);
    }

    // The chunks in the order of the file, each with its CRC checked.
    internal static List<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        Require(png.AsSpan().StartsWith(Signature), "The signature is not that of a PNG.");
        var chunks = new List<(string Type, byte[] Data)>();
        var position = Signature.Length;
        while (position < png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(position));
            var typeAndData = png.AsSpan(position + 4, 4 + length);
            var crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(position + 8 + length));
            Require(crc == Crc(typeAndData), "The CRC of a chunk is wrong.");

            chunks.Add((Encoding.ASCII.GetString(typeAndData[..4]), typeAndData[4..].ToArray()));
            position += 12 + length;
        }

        return chunks;
    }

    // The data of the image as it was before it was compressed: each row with the number of its filter in front.
    internal static byte[] Scanlines(byte[] png) =>
        Inflate(Chunks(png).Where(chunk => chunk.Type == "IDAT").SelectMany(chunk => chunk.Data).ToArray());

    internal static byte[] Inflate(byte[] compressed)
    {
        using var zlib = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var data = new MemoryStream();
        zlib.CopyTo(data);

        return data.ToArray();
    }

    // The five filters of filter method 0. A pixel is less than a byte here, so the byte at the left is the one before.
    private static byte[] Unfiltered(byte filter, ReadOnlySpan<byte> filtered, byte[] above)
    {
        var row = new byte[filtered.Length];
        for (var i = 0; i < row.Length; i++)
        {
            int left = i > 0 ? row[i - 1] : 0;
            int up = above[i];
            int upLeft = i > 0 ? above[i - 1] : 0;
            var predicted = filter switch
            {
                0 => 0,
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Paeth(left, up, upLeft),
                _ => throw new InvalidDataException("A row has a filter that does not exist."),
            };
            row[i] = (byte)(filtered[i] + predicted);
        }

        return row;
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        var estimate = left + up - upLeft;
        var fromLeft = Math.Abs(estimate - left);
        var fromUp = Math.Abs(estimate - up);
        var fromUpLeft = Math.Abs(estimate - upLeft);

        return fromLeft <= fromUp && fromLeft <= fromUpLeft ? left : fromUp <= fromUpLeft ? up : upLeft;
    }

    // Bit by bit, without a table.
    private static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }

    private static void Require(bool holds, string message)
    {
        if (!holds)
        {
            throw new InvalidDataException(message);
        }
    }
}
