using System.Buffers.Binary;

namespace Toykhan.Tugra.Tests;

public class PngTests
{
    private const string Text = "Shelf B-12";

    [Fact]
    public void The_png_options_start_at_ten_pixels_black_on_white_and_the_standard_sizes()
    {
        var options = new PngOptions();

        Assert.Equal(10, options.ModulePixels);
        Assert.Null(options.QuietZone);
        Assert.Null(options.BarHeight);
        Assert.Equal(CodeColor.Black, options.Foreground);
        Assert.Equal(CodeColor.White, options.Background);
        Assert.Equal((290, 290), Size(QrCode.Encode(Text).ToPng()));
    }

    [Fact]
    public void A_QR_code_png_has_the_expected_size_and_pixels()
    {
        var code = QrCode.Encode(Text);
        Assert.Equal(1, code.Version);

        var (width, height, palette, luminance) = TestPng.Read(code.ToPng(new PngOptions { ModulePixels = 3 }));

        Assert.Equal((87, 87), (width, height));
        Assert.Equal([CodeColor.White, CodeColor.Black], palette);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (column, row) = ((x / 3) - 4, (y / 3) - 4);
                var dark = column is >= 0 and < 21 && row is >= 0 and < 21 && code.IsDark(column, row);
                Assert.Equal(dark ? 0 : 255, luminance[(y * width) + x]);
            }
        }
    }

    [Fact]
    public void Only_the_expected_chunks_are_written()
    {
        var png = QrCode.Encode(Text).ToPng(new PngOptions { ModulePixels = 3 });

        var chunks = TestPng.Chunks(png);

        Assert.Equal(["IHDR", "PLTE", "IDAT", "IEND"], chunks.Select(chunk => chunk.Type));
        // 87 by 87 pixels, one bit, a palette, deflate, filter method 0, no interlacing.
        Assert.Equal([0, 0, 0, 87, 0, 0, 0, 87, 1, 3, 0, 0, 0], chunks[0].Data);
        Assert.Equal([255, 255, 255, 0, 0, 0], chunks[1].Data);
        // The header of the zlib stream, then one last block with the fixed codes.
        Assert.Equal([0x78, 0x01], chunks[2].Data[..2]);
        Assert.Equal(0b011, chunks[2].Data[2] & 0b111);
        Assert.Empty(chunks[3].Data);
    }

    [Fact]
    public void The_colors_of_the_palette_are_the_background_then_the_foreground()
    {
        var options = new PngOptions { ModulePixels = 1, Foreground = new CodeColor(1, 2, 3), Background = new CodeColor(250, 251, 252) };

        var chunks = TestPng.Chunks(QrCode.Encode(Text).ToPng(options));

        Assert.Equal([250, 251, 252, 1, 2, 3], chunks.Single(chunk => chunk.Type == "PLTE").Data);
        Assert.DoesNotContain(chunks, chunk => chunk.Type == "tRNS");
    }

    [Theory]
    [InlineData(255, 0)]
    [InlineData(128, 255)]
    [InlineData(255, 254)]
    public void A_transparent_background_writes_tRNS(byte foregroundAlpha, byte backgroundAlpha)
    {
        var options = new PngOptions
        {
            Foreground = new CodeColor(0, 0, 0, foregroundAlpha),
            Background = new CodeColor(255, 255, 255, backgroundAlpha),
        };

        var png = QrCode.Encode(Text).ToPng(options);

        var chunks = TestPng.Chunks(png);
        Assert.Equal(["IHDR", "PLTE", "tRNS", "IDAT", "IEND"], chunks.Select(chunk => chunk.Type));
        Assert.Equal([backgroundAlpha, foregroundAlpha], chunks[2].Data);
        Assert.Equal([options.Background, options.Foreground], TestPng.Read(png).Palette);
    }

    [Fact]
    public void Repeated_rows_are_filtered_up()
    {
        var code = QrCode.Encode(Text);
        const int Pixels = 3;
        // 87 pixels are 11 bytes, after the number of the filter.
        const int Line = 12;

        var lines = TestPng.Scanlines(code.ToPng(new PngOptions { ModulePixels = Pixels }));

        Assert.Equal(87 * Line, lines.Length);
        var rows = Enumerable.Range(0, 87)
            .Select(y => Enumerable.Range(0, 21).Select(x => y / Pixels is >= 4 and < 25 && code.IsDark(x, (y / Pixels) - 4)).ToArray())
            .ToArray();
        for (var y = 0; y < 87; y++)
        {
            var repeated = y > 0 && rows[y].SequenceEqual(rows[y - 1]);
            Assert.Equal(repeated ? 2 : 0, lines[y * Line]);
            if (repeated)
            {
                Assert.All(lines[((y * Line) + 1)..((y + 1) * Line)], value => Assert.Equal(0, value));
            }
        }

        // The quiet rows at the top repeat across modules.
        Assert.Equal(2, lines[3 * Line]);
    }

    [Fact]
    public void The_unused_bits_of_a_row_are_zero()
    {
        // 63 pixels are 8 bytes with one bit left over, and the finder at the top right is dark up to the edge.
        var lines = TestPng.Scanlines(QrCode.Encode(Text).ToPng(new PngOptions { ModulePixels = 3, QuietZone = 0 }));

        Assert.Equal(63 * 9, lines.Length);
        Assert.Equal(0, lines[0]);
        Assert.Equal(0b1111_1110, lines[8]);
        Assert.All(Enumerable.Range(0, 63), y => Assert.Equal(0, lines[(y * 9) + 8] & 1));
    }

    [Fact]
    public void A_barcode_png_is_its_bars_times_its_height()
    {
        var code = Ean13.Encode("978605000000");

        var png = code.ToPng(new PngOptions { ModulePixels = 2 });

        var (width, height, _, luminance) = TestPng.Read(png);
        Assert.Equal((2 * 113, 2 * 69), (width, height));
        var dark = new bool[113];
        var left = 11;
        for (var i = 0; i < code.Widths.Count; i++)
        {
            dark.AsSpan(left, code.Widths[i]).Fill(i % 2 == 0);
            left += code.Widths[i];
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                Assert.Equal(dark[x / 2] ? 0 : 255, luminance[(y * width) + x]);
            }
        }

        // All rows but the first are those above them.
        var lines = TestPng.Scanlines(png);
        var line = 1 + ((width + 7) / 8);
        Assert.All(Enumerable.Range(0, height), y => Assert.Equal(y == 0 ? 0 : 2, lines[y * line]));
    }

    [Fact]
    public void The_quiet_zones_and_the_bar_height_of_the_options_are_used()
    {
        var bars = Code128.Encode(Text);

        Assert.Equal((10 * (bars.ModuleCount + 6), 70), Size(bars.ToPng(new PngOptions { QuietZone = 3, BarHeight = 7 })));
        Assert.Equal((210, 210), Size(QrCode.Encode(Text).ToPng(new PngOptions { QuietZone = 0 })));
    }

    [Fact]
    public void An_image_above_16384_pixels_is_refused()
    {
        var code = QrCode.Encode(Text, new QrOptions { MinVersion = 40 });

        var error = Assert.Throws<ArgumentException>(() => code.ToPng(new PngOptions { ModulePixels = 100 }));

        Assert.Equal("options", error.ParamName);
        Assert.StartsWith("The image would be 18500 × 18500 pixels; the limit is 16384 on each side.", error.Message);
    }

    // A Code 128 barcode of one character has 46 modules: with these quiet zones it is 8192 modules wide.
    [Fact]
    public void The_limit_is_16384_pixels_on_each_side()
    {
        var bars = Code128.Encode("a");
        Assert.Equal(46, bars.ModuleCount);

        Assert.Equal((16384, 2), Size(bars.ToPng(new PngOptions { ModulePixels = 2, QuietZone = 4073, BarHeight = 1 })));
        Assert.Equal((66, 16384), Size(bars.ToPng(new PngOptions { ModulePixels = 1, BarHeight = 16384 })));
        var wide = Assert.Throws<ArgumentException>(() => bars.ToPng(new PngOptions { ModulePixels = 2, QuietZone = 4074, BarHeight = 1 }));
        var high = Assert.Throws<ArgumentException>(() => bars.ToPng(new PngOptions { ModulePixels = 1, BarHeight = 16385 }));

        Assert.StartsWith("The image would be 16388 × 2 pixels;", wide.Message);
        Assert.StartsWith("The image would be 66 × 16385 pixels;", high.Message);
    }

    [Fact]
    public void A_size_that_passes_an_int_is_refused_with_its_pixels()
    {
        var options = new PngOptions { ModulePixels = int.MaxValue, BarHeight = int.MaxValue };

        var error = Assert.Throws<ArgumentException>(() => Code128.Encode("a").ToPng(options));

        Assert.Equal("options", error.ParamName);
        Assert.StartsWith("The image would be 141733920702 × 4611686014132420609 pixels;", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ModulePixels_zero_is_refused(int modulePixels)
    {
        var options = new PngOptions { ModulePixels = modulePixels };
        Action[] writes = [() => QrCode.Encode(Text).ToPng(options), () => Code128.Encode(Text).ToPng(options)];

        foreach (var write in writes)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(write);

            Assert.Equal("options", error.ParamName);
            Assert.Equal(modulePixels, error.ActualValue);
            Assert.StartsWith("ModulePixels must be 1 or more.", error.Message);
        }
    }

    [Fact]
    public void A_transparent_or_equal_foreground_is_refused_for_a_png()
    {
        PngOptions[] refused = [new() { Foreground = new CodeColor(0, 0, 0, 0) }, new() { Foreground = CodeColor.White }];

        foreach (var options in refused)
        {
            foreach (var write in new Action[] { () => QrCode.Encode(Text).ToPng(options), () => Code128.Encode(Text).ToPng(options) })
            {
                Assert.Equal("options", Assert.Throws<ArgumentException>(write).ParamName);
            }
        }
    }

    [Fact]
    public void A_see_through_foreground_of_the_color_of_an_opaque_background_is_refused_for_a_png()
    {
        var options = new PngOptions { Foreground = new CodeColor(255, 255, 255, 128) };
        Action[] writes = [() => QrCode.Encode(Text).ToPng(options), () => Code128.Encode(Text).ToPng(options)];

        foreach (var write in writes)
        {
            var error = Assert.Throws<ArgumentException>(write);

            Assert.Equal("options", error.ParamName);
            Assert.StartsWith("The foreground and the background are the same color", error.Message);
        }
    }

    [Fact]
    public void A_foreground_of_the_color_of_a_transparent_background_is_allowed_for_a_png()
    {
        var options = new PngOptions { Foreground = CodeColor.White, Background = new CodeColor(255, 255, 255, 0) };

        var png = QrCode.Encode(Text).ToPng(options);

        Assert.Equal([options.Background, options.Foreground], TestPng.Read(png).Palette);
    }

    [Fact]
    public void A_quiet_zone_or_bar_height_out_of_range_is_refused_for_a_png()
    {
        var bars = Code128.Encode(Text);
        var code = QrCode.Encode(Text);
        Action[] writes =
        [
            () => code.ToPng(new PngOptions { QuietZone = -1 }),
            () => bars.ToPng(new PngOptions { QuietZone = -1 }),
            () => bars.ToPng(new PngOptions { BarHeight = 0 }),
        ];

        foreach (var write in writes)
        {
            Assert.Equal("options", Assert.Throws<ArgumentOutOfRangeException>(write).ParamName);
        }

        // A QR code has no bars.
        Assert.Equal(code.ToPng(), code.ToPng(new PngOptions { BarHeight = 0 }));
    }

    [Fact]
    public void WritePng_writes_the_same_bytes_as_ToPng()
    {
        var code = QrCode.Encode(Text);
        var bars = Ean13.Encode("978605000000");
        var options = new PngOptions { ModulePixels = 2 };

        using var first = new MemoryStream();
        code.WritePng(first, options);
        using var second = new MemoryStream();
        bars.WritePng(second, options);

        Assert.Equal(code.ToPng(options), first.ToArray());
        Assert.Equal(bars.ToPng(options), second.ToArray());
        // The stream stays open for the caller.
        Assert.True(first.CanWrite);
        Assert.True(second.CanWrite);
    }

    [Fact]
    public void A_stream_that_cannot_take_the_png_is_refused()
    {
        var code = QrCode.Encode(Text);
        var bars = Code128.Encode(Text);
        using var readOnly = new MemoryStream([], writable: false);

        foreach (var write in new Action<Stream>[] { stream => code.WritePng(stream), stream => bars.WritePng(stream) })
        {
            Assert.Equal("stream", Assert.Throws<ArgumentNullException>(() => write(null!)).ParamName);
            Assert.Equal("stream", Assert.Throws<ArgumentException>(() => write(readOnly)).ParamName);
        }
    }

    // The stream is looked at before the PNG is made: with options that are refused too, the error is that of the stream.
    [Fact]
    public void A_stream_is_refused_before_the_png_is_made()
    {
        var code = QrCode.Encode(Text);
        var bars = Code128.Encode(Text);
        var options = new PngOptions { ModulePixels = 0 };
        using var readOnly = new MemoryStream([], writable: false);

        foreach (var write in new Action<Stream>[] { stream => code.WritePng(stream, options), stream => bars.WritePng(stream, options) })
        {
            Assert.Equal("stream", Assert.Throws<ArgumentNullException>(() => write(null!)).ParamName);
            Assert.Equal("stream", Assert.Throws<ArgumentException>(() => write(readOnly)).ParamName);
        }
    }

    [Fact]
    public void No_png_is_written_when_the_options_are_refused()
    {
        using var stream = new MemoryStream();

        Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode(Text).WritePng(stream, new PngOptions { ModulePixels = 0 }));

        Assert.Equal(0, stream.Length);
    }

    // The writer of the library uses only two of the filters; the reader of the tests has all five.
    [Fact]
    public void The_test_reader_reverses_all_five_filters()
    {
        byte[][] rows = [[0xF0, 0x0F], [0x12, 0x34], [0x80, 0x01], [0xFF, 0xFE], [0x55, 0xAA], [0x10, 0x77]];
        byte[] lines =
        [
            0, 0xF0, 0x0F,
            // Sub: less the byte at the left.
            1, 0x12, 0x34 - 0x12,
            // Up: less the byte above.
            2, 0x80 - 0x12, unchecked((byte)(0x01 - 0x34)),
            // Average: less half of the left and the upper byte together.
            3, 0xFF - (0x80 / 2), 0xFE - ((0xFF + 0x01) / 2),
            // Paeth takes the one of left, up and upLeft nearest to left + up - upLeft: here the upper one, then the left one.
            4, unchecked((byte)(0x55 - 0xFF)), 0xAA - 0x55,
            // And here the upper one, then the upper left one.
            4, unchecked((byte)(0x10 - 0x55)), 0x77 - 0x55,
        ];
        var png = Png(16, 6, lines);

        var luminance = TestPng.Read(png).Luminance;

        for (var y = 0; y < 6; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                var dark = (rows[y][x / 8] & (0x80 >> (x % 8))) != 0;
                Assert.Equal(dark ? 0 : 255, luminance[(y * 16) + x]);
            }
        }
    }

    [Fact]
    public void The_test_reader_refuses_a_wrong_CRC()
    {
        var png = QrCode.Encode(Text).ToPng();
        png[^1] ^= 1;

        Assert.Throws<InvalidDataException>(() => TestPng.Chunks(png));
    }

    private static (int Width, int Height) Size(byte[] png)
    {
        var (width, height, _, _) = TestPng.Read(png);

        return (width, height);
    }

    // A black and white image of the given scanlines, compressed by the framework; the CRC is that of the library, which has its own test.
    private static byte[] Png(int width, int height, byte[] lines)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 1;
        header[9] = 3;
        using var compressed = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(lines);
        }

        var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        foreach (var (type, data) in new[] { ("IHDR", header), ("PLTE", [255, 255, 255, 0, 0, 0]), ("IDAT", compressed.ToArray()), ("IEND", []) })
        {
            byte[] typeAndData = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
            var number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(typeAndData);
            BinaryPrimitives.WriteUInt32BigEndian(number, Crc32.Compute(typeAndData));
            png.Write(number);
        }

        return png.ToArray();
    }
}
