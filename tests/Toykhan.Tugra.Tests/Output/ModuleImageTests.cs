namespace Toykhan.Tugra.Tests;

public class ModuleImageTests
{
    [Fact]
    public void The_quiet_zone_is_four_modules_around_a_QR_code()
    {
        var code = QrCode.Encode("Shelf B-12");

        var image = ModuleImage.Of(code, 4);

        Assert.Equal(29, image.Width);
        Assert.Equal(29, image.Height);
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var inside = x is >= 4 and < 25 && y is >= 4 and < 25;
                Assert.Equal(inside && code.IsDark(x - 4, y - 4), image.IsDark(x, y));
            }
        }

        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 29 29\">\n", code.ToSvg());
    }

    [Fact]
    public void A_barcode_has_its_quiet_zones_at_the_sides_only()
    {
        var code = Ean13.Encode("978605000000");

        var image = ModuleImage.Of(code, 3, 2, 5);

        Assert.Equal(100, image.Width);
        Assert.Equal(5, image.Height);
        for (var y = 0; y < image.Height; y++)
        {
            Assert.False(image.IsDark(2, y));
            Assert.True(image.IsDark(3, y));
            Assert.False(image.IsDark(4, y));
            Assert.True(image.IsDark(97, y));
            Assert.False(image.IsDark(98, y));
        }
    }

    [Fact]
    public void Rows_that_repeat_are_one_group()
    {
        var bars = ModuleImage.Of(Code128.Encode("Order 1024"), 10, 10, 20);
        var symbol = ModuleImage.Of(QrCode.Encode("Shelf B-12"), 4);

        Assert.All(Enumerable.Range(0, bars.Height), y => Assert.True(bars.RowEquals(0, y)));
        // The quiet rows above and below are alike; the first row of the finders is not one of them.
        Assert.True(symbol.RowEquals(0, 3));
        Assert.True(symbol.RowEquals(0, 28));
        Assert.False(symbol.RowEquals(3, 4));
        Assert.False(symbol.RowEquals(4, 5));
        for (var y1 = 0; y1 < symbol.Height; y1++)
        {
            for (var y2 = 0; y2 < symbol.Height; y2++)
            {
                var alike = Enumerable.Range(0, symbol.Width).All(x => symbol.IsDark(x, y1) == symbol.IsDark(x, y2));
                Assert.Equal(alike, symbol.RowEquals(y1, y2));
            }
        }

        Assert.All(Svg.Rectangles(Code128.Encode("Order 1024").ToSvg()), bar => Assert.Equal((0, 50), (bar.Y, bar.Height)));

        // A group ends at the first row that differs, or at the bottom of the content.
        var content = symbol.Content;
        Assert.Equal(20, bars.GroupEnd(0));
        for (var top = content.Top; top < content.Bottom; top++)
        {
            var end = top + 1;
            while (end < content.Bottom && symbol.RowEquals(top, end))
            {
                end++;
            }

            Assert.Equal(end, symbol.GroupEnd(top));
        }
    }

    // The rows of a barcode are its bars: the end of their group is known without walking them. Walking int.MaxValue rows a thousand times
    // would take minutes.
    [Fact(Timeout = 30_000)]
    public async Task The_group_of_the_highest_bars_ends_without_walking_its_rows()
    {
        var bars = ModuleImage.Of(Code128.Encode("a"), 10, 10, int.MaxValue);

        var ends = await Task.Run(() => Enumerable.Range(0, 1_000).Select(_ => bars.GroupEnd(0)).ToList());

        Assert.All(ends, end => Assert.Equal(int.MaxValue, end));
    }

    // Found by search: the two rows differ in one column only, at one end of the content.
    [Theory]
    [InlineData("qasjnjkt", 20, 21, 24)]
    [InlineData("wfvwryrzvlvrg", 16, 24, 4)]
    public void Rows_that_differ_in_an_outer_column_of_the_content_are_not_alike(string text, int y1, int y2, int column)
    {
        var image = ModuleImage.Of(QrCode.Encode(text), 4);

        Assert.Equal([column], Enumerable.Range(0, image.Width).Where(x => image.IsDark(x, y1) != image.IsDark(x, y2)));
        Assert.False(image.RowEquals(y1, y2));
    }

    // Three times this width does not fit an int.
    [Fact]
    public void The_default_bar_height_of_the_widest_barcodes_does_not_pass_an_int()
    {
        var image = ModuleImage.WithOptions(Code128.Encode("a"), 400_000_000, null);

        Assert.Equal(800_000_046, image.Width);
        Assert.Equal(120_000_007, image.Height);
    }

    [Fact]
    public void An_image_may_be_int_MaxValue_modules_wide_and_no_wider()
    {
        Assert.Equal(int.MaxValue, OutputChecks.Width(1, int.MaxValue - 1, 0));

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => OutputChecks.Width(2, int.MaxValue - 1, 0));

        Assert.Equal("options", error.ParamName);
        Assert.Equal(int.MaxValue - 1, error.ActualValue);
        Assert.StartsWith("The image would be 2147483648 modules wide; the limit is 2147483647.", error.Message);
    }
}
