using System.Globalization;
using System.Text;

namespace Toykhan.Tugra.Tests;

public class SvgTests
{
    private const string Text = "Shelf B-12";

    [Fact]
    public void Black_and_white_are_opaque()
    {
        Assert.Equal(new CodeColor(0, 0, 0, 255), CodeColor.Black);
        Assert.Equal(new CodeColor(255, 255, 255, 255), CodeColor.White);
    }

    [Fact]
    public void The_options_start_at_millimetres_black_on_white_and_the_standard_sizes()
    {
        var options = new SvgOptions();

        Assert.Null(options.QuietZone);
        Assert.Null(options.ModuleSize);
        Assert.Null(options.BarHeight);
        Assert.Equal(SvgUnit.Millimetre, options.Unit);
        Assert.Equal(CodeColor.Black, options.Foreground);
        Assert.Equal(CodeColor.White, options.Background);
    }

    [Fact]
    public void A_QR_code_svg_is_one_path()
    {
        var svg = QrCode.Encode(Text).ToSvg();

        var lines = svg.Split('\n');
        Assert.Equal(5, lines.Length);
        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 29 29\">", lines[0]);
        Assert.Equal("<rect width=\"29\" height=\"29\" fill=\"#FFFFFF\"/>", lines[1]);
        Assert.StartsWith("<path d=\"M4 4h7v1h-7z", lines[2]);
        Assert.EndsWith("z\" fill=\"#000000\"/>", lines[2]);
        Assert.Equal("</svg>", lines[3]);
        Assert.Equal("", lines[4]);
        Assert.Equal(svg.IndexOf("<path", StringComparison.Ordinal), svg.LastIndexOf("<path", StringComparison.Ordinal));
        Assert.DoesNotContain('\r', svg);
    }

    [Fact]
    public void The_path_paints_each_dark_module_once()
    {
        var code = QrCode.Encode("Order 1024: 3 books, shelf B-12");
        var size = code.Size + 4;

        var painted = new int[size, size];
        foreach (var (left, top, width, height) in Svg.Rectangles(code.ToSvg(new SvgOptions { QuietZone = 2 })))
        {
            for (var y = top; y < top + height; y++)
            {
                for (var x = left; x < left + width; x++)
                {
                    painted[x, y]++;
                }
            }
        }

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dark = x >= 2 && y >= 2 && x < size - 2 && y < size - 2 && code.IsDark(x - 2, y - 2);
                Assert.Equal(dark ? 1 : 0, painted[x, y]);
            }
        }
    }

    [Fact]
    public void Each_bar_is_one_rectangle()
    {
        var code = Code128.Encode("Order 1024");

        var bars = Svg.Rectangles(code.ToSvg());

        Assert.Equal((code.Widths.Count + 1) / 2, bars.Count);
        var left = 10;
        for (var i = 0; i < code.Widths.Count; i++)
        {
            if (i % 2 == 0)
            {
                Assert.Equal((left, 0, code.Widths[i], 50), bars[i / 2]);
            }

            left += code.Widths[i];
        }
    }

    // The longest text gives some 720,000 modules and bars of some 108,000: comparing the rows module by module would take minutes.
    [Fact(Timeout = 30_000)]
    public async Task The_longest_barcode_is_written_without_comparing_its_rows()
    {
        var code = Code128.Encode(new string('~', 65_535));

        var svg = await Task.Run(() => code.ToSvg());

        Assert.Equal((code.Widths.Count + 1) / 2, Svg.Rectangles(svg).Count);
    }

    [Theory]
    [InlineData(SvgUnit.Pixel, "px")]
    [InlineData(SvgUnit.Point, "pt")]
    [InlineData(SvgUnit.Millimetre, "mm")]
    [InlineData(SvgUnit.Centimetre, "cm")]
    [InlineData(SvgUnit.Inch, "in")]
    public void Width_and_height_are_written_in_the_unit(SvgUnit unit, string name)
    {
        var svg = QrCode.Encode(Text).ToSvg(new SvgOptions { ModuleSize = 0.33, Unit = unit });

        Assert.Contains($"viewBox=\"0 0 29 29\" width=\"9.57{name}\" height=\"9.57{name}\">\n", svg);
    }

    [Fact]
    public void Width_is_that_of_the_modules_and_height_that_of_the_bars()
    {
        var svg = Ean13.Encode("978605000000").ToSvg(new SvgOptions { ModuleSize = 0.33 });

        Assert.Contains("viewBox=\"0 0 113 69\" width=\"37.29mm\" height=\"22.77mm\">\n", svg);
        Assert.Contains("<rect width=\"113\" height=\"69\" fill=\"#FFFFFF\"/>\n", svg);
    }

    [Theory]
    [InlineData(1.0 / 3, "9.6667")]
    [InlineData(2.0, "58")]
    [InlineData(0.1, "2.9")]
    public void Sizes_have_at_most_four_decimals_and_no_trailing_zeros(double moduleSize, string written)
    {
        var svg = QrCode.Encode(Text).ToSvg(new SvgOptions { ModuleSize = moduleSize });

        Assert.Contains($"width=\"{written}mm\"", svg);
    }

    [Fact]
    public void Numbers_do_not_follow_the_Turkish_culture()
    {
        var options = new SvgOptions { ModuleSize = 0.33, Foreground = new CodeColor(0, 0, 0, 128) };
        var expected = QrCode.Encode(Text).ToSvg(options);
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            var svg = QrCode.Encode(Text).ToSvg(options);

            Assert.Equal(expected, svg);
            Assert.Contains("width=\"9.57mm\"", svg);
            Assert.Contains("fill-opacity=\"0.502\"", svg);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Colors_are_upper_case_hexadecimal_and_opacity_is_written_when_not_opaque()
    {
        var options = new SvgOptions { Foreground = new CodeColor(0x0A, 0xBC, 0xDE, 128), Background = new CodeColor(0xFE, 0xF0, 0x0F, 1) };

        var svg = QrCode.Encode(Text).ToSvg(options);

        Assert.Contains("<rect width=\"29\" height=\"29\" fill=\"#FEF00F\" fill-opacity=\"0.0039\"/>\n", svg);
        Assert.Contains("z\" fill=\"#0ABCDE\" fill-opacity=\"0.502\"/>\n", svg);
    }

    [Fact]
    public void A_transparent_background_has_no_rectangle()
    {
        var svg = QrCode.Encode(Text).ToSvg(new SvgOptions { Background = new CodeColor(255, 255, 255, 0) });

        Assert.DoesNotContain("<rect", svg);
        Assert.Equal(4, svg.Split('\n').Length);
    }

    [Fact]
    public void A_transparent_or_equal_foreground_is_refused()
    {
        var code = QrCode.Encode(Text);
        var bars = Code128.Encode(Text);
        (SvgOptions Options, string Message)[] cases =
        [
            (new SvgOptions { Foreground = new CodeColor(0, 0, 0, 0) }, "The foreground is transparent; the code would not be seen."),
            (new SvgOptions { Foreground = default, Background = default }, "The foreground is transparent; the code would not be seen."),
            (new SvgOptions { Foreground = CodeColor.White }, "The foreground and the background are the same color"),
        ];

        foreach (var (options, message) in cases)
        {
            foreach (var write in new Action[] { () => code.ToSvg(options), () => bars.ToSvg(options) })
            {
                var error = Assert.Throws<ArgumentException>(write);

                Assert.Equal("options", error.ParamName);
                Assert.StartsWith(message, error.Message);
            }
        }
    }

    [Fact]
    public void A_see_through_foreground_of_the_color_of_an_opaque_background_is_refused()
    {
        var options = new SvgOptions { Foreground = new CodeColor(255, 255, 255, 128) };
        Action[] writes = [() => QrCode.Encode(Text).ToSvg(options), () => Code128.Encode(Text).ToSvg(options)];

        foreach (var write in writes)
        {
            var error = Assert.Throws<ArgumentException>(write);

            Assert.Equal("options", error.ParamName);
            Assert.StartsWith("The foreground and the background are the same color", error.Message);
        }
    }

    // The background is white. The same color in both is refused at any opacity; a see-through foreground of that color is refused only over a
    // fully opaque background, and a foreground that differs in one channel is another color.
    [Theory]
    [InlineData(255, 255, 255, 128, 128, true)]
    [InlineData(255, 255, 255, 255, 254, false)]
    [InlineData(0, 255, 255, 255, 255, false)]
    [InlineData(255, 0, 255, 255, 255, false)]
    [InlineData(255, 255, 0, 255, 255, false)]
    public void Only_a_foreground_that_cannot_differ_from_a_white_background_is_refused(
        byte red, byte green, byte blue, byte alpha, byte backgroundAlpha, bool refused)
    {
        var options = new SvgOptions
        {
            Foreground = new CodeColor(red, green, blue, alpha),
            Background = new CodeColor(255, 255, 255, backgroundAlpha),
        };

        var error = Record.Exception(() => QrCode.Encode(Text).ToSvg(options));

        if (refused)
        {
            var argument = Assert.IsType<ArgumentException>(error);
            Assert.Equal("options", argument.ParamName);
            Assert.StartsWith("The foreground and the background are the same color", argument.Message);
        }
        else
        {
            Assert.Null(error);
        }
    }

    // What is behind a transparent background is not known, so the color it names does not count.
    [Fact]
    public void A_foreground_of_the_color_of_a_transparent_background_is_allowed()
    {
        var svg = QrCode.Encode(Text).ToSvg(
            new SvgOptions { Foreground = CodeColor.White, Background = new CodeColor(255, 255, 255, 0) });

        Assert.Contains(" fill=\"#FFFFFF\"/>", svg);
    }

    [Fact]
    public void QuietZone_zero_is_allowed_and_minus_one_is_refused()
    {
        var code = QrCode.Encode(Text);
        var bars = Ean13.Encode("978605000000");

        Assert.Contains("viewBox=\"0 0 21 21\"", code.ToSvg(new SvgOptions { QuietZone = 0 }));
        Assert.Contains("viewBox=\"0 0 95 69\"", bars.ToSvg(new SvgOptions { QuietZone = 0 }));
        foreach (var write in new Action<SvgOptions>[] { options => code.ToSvg(options), options => bars.ToSvg(options) })
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => write(new SvgOptions { QuietZone = -1 }));

            Assert.Equal("options", error.ParamName);
            Assert.Equal(-1, error.ActualValue);
            Assert.StartsWith("QuietZone must be 0 or more, or null.", error.Message);
        }
    }

    [Fact]
    public void The_standard_quiet_zones_of_a_barcode_are_its_own_and_a_given_one_is_at_both_sides()
    {
        var ean = Ean13.Encode("978605000000");
        var code128 = Code128.Encode(Text);

        Assert.Contains("viewBox=\"0 0 113 69\"", ean.ToSvg());
        Assert.Equal(11, Svg.Rectangles(ean.ToSvg())[0].X);
        Assert.Contains($"viewBox=\"0 0 {code128.ModuleCount + 20} 50\"", code128.ToSvg());
        Assert.Contains("viewBox=\"0 0 101 69\"", ean.ToSvg(new SvgOptions { QuietZone = 3 }));
        Assert.Equal(3, Svg.Rectangles(ean.ToSvg(new SvgOptions { QuietZone = 3 }))[0].X);
    }

    [Fact]
    public void Ean13_default_height_is_69()
    {
        var bars = Svg.Rectangles(Ean13.Encode("978605000000").ToSvg());

        Assert.Equal(30, bars.Count);
        Assert.All(bars, bar => Assert.Equal((0, 69), (bar.Y, bar.Height)));
    }

    // The quiet rows and columns hold nothing to write: going through them one by one would take minutes for so wide a quiet zone. Version 1
    // has few groups of rows; the 177 of version 40 also show that the columns at the sides are not gone through for each group.
    [Theory(Timeout = 30_000)]
    [InlineData(1, 1_073_741_813)]
    [InlineData(2_300, 1_073_741_735)]
    public async Task The_widest_quiet_zone_is_written_without_going_through_it(int characters, int quiet)
    {
        var code = QrCode.Encode(new string('a', characters));

        var svg = await Task.Run(() => code.ToSvg(new SvgOptions { QuietZone = quiet }));

        Assert.Contains("viewBox=\"0 0 2147483647 2147483647\"", svg);
        var near = Svg.Rectangles(code.ToSvg(new SvgOptions { QuietZone = 0 }));
        var far = Svg.Rectangles(svg);
        Assert.Equal(near.Select(r => (r.X + quiet, r.Y + quiet, r.Width, r.Height)), far.Select(r => (r.X, r.Y, r.Width, r.Height)));
    }

    // The bars are one group of rows, however high they are.
    [Fact(Timeout = 30_000)]
    public async Task The_highest_bars_are_written()
    {
        var code = Code128.Encode("a");

        var svg = await Task.Run(() => code.ToSvg(new SvgOptions { BarHeight = int.MaxValue }));

        Assert.All(Svg.Rectangles(svg), bar => Assert.Equal((0, int.MaxValue), (bar.Y, bar.Height)));
    }

    // Fifteen percent of the whole width, the quiet zones included, rounded up, and not under 50: 605 modules give 90.75 and 585 give 87.75.
    [Theory]
    [InlineData(50, null, 605, 91)]
    [InlineData(50, 0, 585, 88)]
    [InlineData(1, null, 66, 50)]
    [InlineData(32, null, 407, 62)]
    [InlineData(35, null, 440, 66)]
    public void Code128_default_height_follows_the_width(int characters, int? quietZone, int width, int height)
    {
        var svg = Code128.Encode(new string('a', characters)).ToSvg(new SvgOptions { QuietZone = quietZone });

        Assert.Contains($"viewBox=\"0 0 {width} {height}\"", svg);
    }

    [Fact]
    public void A_bar_height_below_one_is_refused_for_bars_and_ignored_for_a_QR_code()
    {
        var bars = Code128.Encode(Text);
        var code = QrCode.Encode(Text);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => bars.ToSvg(new SvgOptions { BarHeight = 0 }));

        Assert.Equal("options", error.ParamName);
        Assert.Equal(0, error.ActualValue);
        Assert.StartsWith("BarHeight must be 1 or more, or null.", error.Message);
        Assert.All(Svg.Rectangles(bars.ToSvg(new SvgOptions { BarHeight = 1 })), bar => Assert.Equal(1, bar.Height));
        Assert.Equal(code.ToSvg(), code.ToSvg(new SvgOptions { BarHeight = 0 }));
    }

    // The last two are finite and positive, but the width that would be written is not.
    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.MaxValue)]
    [InlineData(1e-9)]
    public void A_module_size_that_gives_no_size_is_refused(double moduleSize)
    {
        var options = new SvgOptions { ModuleSize = moduleSize };

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode(Text).ToSvg(options));

        Assert.Equal("options", error.ParamName);
        Assert.Equal(moduleSize, error.ActualValue);
        Assert.StartsWith("ModuleSize must be a positive number that gives a finite size of at least 0.0001, or null.", error.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void A_unit_that_is_none_of_the_five_is_refused(int unit)
    {
        var options = new SvgOptions { Unit = (SvgUnit)unit };

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode(Text).ToSvg(options));

        Assert.Equal("options", error.ParamName);
        Assert.StartsWith("Unit must be Pixel, Point, Millimetre, Centimetre or Inch.", error.Message);
    }

    [Fact]
    public void A_quiet_zone_that_no_image_holds_is_refused()
    {
        var options = new SvgOptions { QuietZone = int.MaxValue };
        Action[] writes = [() => QrCode.Encode(Text).ToSvg(options), () => Code128.Encode(Text).ToSvg(options)];

        foreach (var write in writes)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(write);

            Assert.Equal("options", error.ParamName);
            Assert.Contains("modules wide; the limit is 2147483647.", error.Message);
        }
    }

    [Fact]
    public void WriteSvg_writes_the_same_bytes_as_ToSvg_without_a_BOM()
    {
        var code = QrCode.Encode(Text);
        var bars = Ean13.Encode("978605000000");
        var options = new SvgOptions { ModuleSize = 0.33 };

        using var first = new MemoryStream();
        code.WriteSvg(first, options);
        using var second = new MemoryStream();
        bars.WriteSvg(second, options);

        Assert.Equal((byte)'<', first.ToArray()[0]);
        Assert.Equal(Encoding.UTF8.GetBytes(code.ToSvg(options)), first.ToArray());
        Assert.Equal(Encoding.UTF8.GetBytes(bars.ToSvg(options)), second.ToArray());
        // The stream stays open for the caller.
        Assert.True(first.CanWrite);
        Assert.True(second.CanWrite);
    }

    [Fact]
    public void A_stream_that_cannot_take_the_svg_is_refused()
    {
        var code = QrCode.Encode(Text);
        var bars = Code128.Encode(Text);
        using var readOnly = new MemoryStream([], writable: false);

        foreach (var write in new Action<Stream>[] { stream => code.WriteSvg(stream), stream => bars.WriteSvg(stream) })
        {
            Assert.Equal("stream", Assert.Throws<ArgumentNullException>(() => write(null!)).ParamName);
            Assert.Equal("stream", Assert.Throws<ArgumentException>(() => write(readOnly)).ParamName);
        }
    }

    // The stream is looked at before the SVG is made: with options that are refused too, the error is that of the stream.
    [Fact]
    public void A_stream_is_refused_before_the_svg_is_made()
    {
        var code = QrCode.Encode(Text);
        var bars = Code128.Encode(Text);
        var options = new SvgOptions { QuietZone = -1 };
        using var readOnly = new MemoryStream([], writable: false);

        foreach (var write in new Action<Stream>[] { stream => code.WriteSvg(stream, options), stream => bars.WriteSvg(stream, options) })
        {
            Assert.Equal("stream", Assert.Throws<ArgumentNullException>(() => write(null!)).ParamName);
            Assert.Equal("stream", Assert.Throws<ArgumentException>(() => write(readOnly)).ParamName);
        }
    }

    [Fact]
    public void Nothing_is_written_when_the_options_are_refused()
    {
        using var stream = new MemoryStream();

        Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode(Text).WriteSvg(stream, new SvgOptions { QuietZone = -1 }));

        Assert.Equal(0, stream.Length);
    }
}
