using System.Text;

namespace Toykhan.Tugra.Tests;

public class QrCodeTests
{
    [Fact]
    public void The_options_start_at_medium_any_version_and_the_best_mask()
    {
        var options = new QrOptions();

        Assert.Equal(QrErrorCorrection.Medium, options.ErrorCorrection);
        Assert.Equal(1, options.MinVersion);
        Assert.Equal(40, options.MaxVersion);
        Assert.Null(options.Mask);
    }

    [Fact]
    public void No_options_are_the_default_options()
    {
        var code = QrCode.Encode("Shelf B-12");
        var same = QrCode.Encode("Shelf B-12", new QrOptions());

        Assert.Equal(QrErrorCorrection.Medium, code.ErrorCorrection);
        Assert.Equal(1, code.Version);
        Assert.Equal(21, code.Size);
        Assert.Equal(Modules(same), Modules(code));
    }

    // The data is a single byte, which every version has room for at every level: the level is not raised.
    [Theory]
    [InlineData(QrErrorCorrection.Low)]
    [InlineData(QrErrorCorrection.Medium)]
    [InlineData(QrErrorCorrection.Quartile)]
    [InlineData(QrErrorCorrection.High)]
    public void The_level_asked_for_is_the_level_of_the_code(QrErrorCorrection level)
    {
        var code = QrCode.Encode("1", new QrOptions { ErrorCorrection = level });

        Assert.Equal(level, code.ErrorCorrection);
        Assert.Equal(1, code.Version);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void A_fixed_mask_is_the_mask_of_the_code(int mask)
    {
        var code = QrCode.Encode("Shelf B-12", new QrOptions { Mask = mask });

        Assert.Equal(mask, code.Mask);
    }

    [Theory]
    [InlineData(5, 40, 5)]
    [InlineData(40, 40, 40)]
    [InlineData(1, 1, 1)]
    public void The_version_stays_in_the_range_of_the_options(int min, int max, int version)
    {
        var code = QrCode.Encode("Shelf B-12", new QrOptions { MinVersion = min, MaxVersion = max });

        Assert.Equal(version, code.Version);
        Assert.Equal(17 + (4 * version), code.Size);
    }

    // The character counts widen from version 10 and again from version 27.
    [Theory]
    [InlineData(180, 9)]
    [InlineData(181, 10)]
    [InlineData(1059, 26)]
    [InlineData(1060, 27)]
    public void The_smallest_version_that_holds_the_data_is_chosen(int length, int version)
    {
        var data = Enumerable.Repeat((byte)'a', length).ToArray();

        Assert.Equal(version, QrCode.Encode(data).Version);
    }

    [Fact]
    public void Text_and_data_beyond_the_largest_version_are_refused_with_the_size_and_the_limit()
    {
        var options = new QrOptions { MaxVersion = 9 };
        const string message = "The data is 181 bytes and needs 1460 bits; a QR code of version 9 at level Medium holds 1456 bits.";

        var text = Assert.Throws<ArgumentException>(() => QrCode.Encode(new string('a', 181), options));
        var data = Assert.Throws<ArgumentException>(() => QrCode.Encode(Enumerable.Repeat((byte)'a', 181).ToArray(), options));

        Assert.Equal("text", text.ParamName);
        Assert.StartsWith(message, text.Message);
        Assert.Equal("data", data.ParamName);
        Assert.StartsWith(message, data.Message);
    }

    [Fact]
    public void Empty_text_is_refused()
    {
        var text = Assert.Throws<ArgumentException>(() => QrCode.Encode(""));
        var data = Assert.Throws<ArgumentException>(() => QrCode.Encode(ReadOnlySpan<byte>.Empty));

        Assert.Equal("text", text.ParamName);
        Assert.StartsWith("The text is empty; a QR code needs at least one byte.", text.Message);
        Assert.Equal("data", data.ParamName);
        Assert.StartsWith("The data is empty; a QR code needs at least one byte.", data.Message);
    }

    [Fact]
    public void No_text_is_refused()
    {
        var error = Assert.Throws<ArgumentNullException>(() => QrCode.Encode((string)null!));

        Assert.Equal("text", error.ParamName);
    }

    // The strings are written here and not as theory data: an attribute cannot hold half of a surrogate pair.
    [Fact]
    public void An_unpaired_surrogate_is_refused_with_its_index()
    {
        (string Text, int Index)[] cases =
        [
            ("Kitap \uD83D", 6),
            ("\uDE00 raf", 0),
            ("raf \uD83D raf", 4),
            ("\uD83D\uDCDA\uDCDA", 2),
            (new string('a', 5000) + "\uD800", 5000),
        ];

        foreach (var (text, index) in cases)
        {
            var error = Assert.Throws<ArgumentException>(() => QrCode.Encode(text));

            Assert.Equal("text", error.ParamName);
            Assert.StartsWith($"The text has an unpaired surrogate at index {index}.", error.Message);
            Assert.Equal(index, Assert.IsType<EncoderFallbackException>(error.InnerException).Index);
        }
    }

    [Theory]
    [InlineData(1, 40, 8)]
    [InlineData(1, 40, -1)]
    [InlineData(0, 40, null)]
    [InlineData(41, 41, null)]
    [InlineData(1, 0, null)]
    [InlineData(1, 41, null)]
    [InlineData(10, 9, null)]
    public void Options_out_of_range_are_refused(int min, int max, int? mask)
    {
        var options = new QrOptions { MinVersion = min, MaxVersion = max, Mask = mask };

        var text = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode("Shelf B-12", options));
        var data = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode("Shelf B-12"u8, options));

        Assert.Equal("options", text.ParamName);
        Assert.Equal("options", data.ParamName);
    }

    [Theory]
    [InlineData(1, 40, 8, "Mask must be between 0 and 7, or null.", 8)]
    [InlineData(1, 40, -1, "Mask must be between 0 and 7, or null.", -1)]
    [InlineData(0, 40, null, "MinVersion must be between 1 and 40.", 0)]
    [InlineData(41, 41, null, "MinVersion must be between 1 and 40.", 41)]
    [InlineData(1, 0, null, "MaxVersion must be between 1 and 40.", 0)]
    [InlineData(1, 41, null, "MaxVersion must be between 1 and 40.", 41)]
    [InlineData(10, 9, null, "MinVersion 10 is above MaxVersion 9.", 10)]
    public void An_option_out_of_range_is_named_with_its_limit_and_value(int min, int max, int? mask, string message, int value)
    {
        var options = new QrOptions { MinVersion = min, MaxVersion = max, Mask = mask };

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode("Shelf B-12", options));

        Assert.StartsWith(message, error.Message);
        Assert.Equal(value, error.ActualValue);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void A_level_that_is_none_of_the_four_is_refused(int level)
    {
        var options = new QrOptions { ErrorCorrection = (QrErrorCorrection)level };

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode("Shelf B-12", options));

        Assert.Equal("options", error.ParamName);
        Assert.StartsWith("ErrorCorrection must be Low, Medium, Quartile or High.", error.Message);
        Assert.Equal((QrErrorCorrection)level, error.ActualValue);
    }

    // The options are looked at before the text is written as UTF-8, and an empty or a broken text before the symbols are tried.
    [Fact]
    public void Options_are_refused_before_the_text_is_looked_at()
    {
        var options = new QrOptions { Mask = 8 };

        foreach (var text in new[] { "", "raf " + (char)0xD83D, new string('a', 8000) })
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode(text, options));

            Assert.Equal("options", error.ParamName);
        }
    }

    [Fact]
    public void A_broken_text_is_refused_before_one_that_does_not_fit()
    {
        var error = Assert.Throws<ArgumentException>(() => QrCode.Encode(new string('a', 8000) + (char)0xD800));

        Assert.StartsWith("The text has an unpaired surrogate at index 8000.", error.Message);
    }

    // A text whose UTF-8 form passes the length of an array would take gigabytes; the encoding stands in for it here.
    [Fact]
    public void A_text_whose_UTF8_form_no_array_holds_is_refused_with_the_limit()
    {
        var error = Assert.Throws<ArgumentException>(() => QrCode.ToUtf8(new OverflowingEncoding(), "Shelf B-12"));

        Assert.Equal("text", error.ParamName);
        Assert.StartsWith(
            "The text of 10 characters is too long: its UTF-8 form does not fit in an array, and a QR code holds at most 2953 bytes "
                + "in byte mode.",
            error.Message);
        Assert.IsType<ArgumentOutOfRangeException>(error.InnerException);
    }

    [Fact]
    public void A_null_array_is_empty_data()
    {
        var error = Assert.Throws<ArgumentException>(() => QrCode.Encode((byte[])null!));

        Assert.Equal("data", error.ParamName);
        Assert.StartsWith("The data is empty; a QR code needs at least one byte.", error.Message);
    }

    [Fact]
    public void Turkish_text_is_encoded_as_UTF8()
    {
        // "Çağlayan Kitabevi": Ç is C3 87 and ğ is C4 9F.
        byte[] utf8 = [0xC3, 0x87, 0x61, 0xC4, 0x9F, .. "layan Kitabevi"u8];

        var code = QrCode.Encode("Çağlayan Kitabevi");

        Assert.Equal(Modules(QrCode.Encode(utf8)), Modules(code));
    }

    [Fact]
    public void A_surrogate_pair_is_encoded_as_one_character()
    {
        byte[] utf8 = [0xF0, 0x9F, 0x93, 0x9A];

        Assert.Equal(Modules(QrCode.Encode(utf8)), Modules(QrCode.Encode("\uD83D\uDCDA")));
    }

    [Fact]
    public void The_same_input_gives_the_same_matrix_twice()
    {
        const string text = "Order 1024: 3 books, shelf B-12";

        var first = QrCode.Encode(text);
        var second = QrCode.Encode(text);

        Assert.Equal(first.Mask, second.Mask);
        Assert.Equal(Modules(first), Modules(second));
    }

    [Fact]
    public void The_code_does_not_change_with_the_data_it_was_made_from()
    {
        var data = "Shelf B-12"u8.ToArray();
        var code = QrCode.Encode(data);
        var before = Modules(code);

        Array.Clear(data);

        Assert.Equal(before, Modules(code));
    }

    [Fact]
    public void The_finders_are_at_three_corners()
    {
        var code = QrCode.Encode("Shelf B-12");
        var last = code.Size - 1;

        Assert.True(code.IsDark(0, 0));
        Assert.False(code.IsDark(1, 1));
        Assert.True(code.IsDark(last, 0));
        Assert.True(code.IsDark(0, last));
        Assert.True(code.IsDark(3, 3));
        Assert.False(code.IsDark(7, 7));
    }

    [Theory]
    [InlineData(-1, 0, "x")]
    [InlineData(21, 0, "x")]
    [InlineData(0, -1, "y")]
    [InlineData(0, 21, "y")]
    public void A_module_outside_the_symbol_is_refused(int x, int y, string paramName)
    {
        var code = QrCode.Encode("Shelf B-12");

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => code.IsDark(x, y));

        Assert.Equal(paramName, error.ParamName);
        Assert.StartsWith($"{paramName} must be between 0 and 20.", error.Message);
        Assert.Equal(paramName == "x" ? x : y, error.ActualValue);
    }

    private sealed class OverflowingEncoding : UTF8Encoding
    {
        public override byte[] GetBytes(string s) => throw new ArgumentOutOfRangeException(nameof(s));
    }

    private static bool[] Modules(QrCode code) =>
        Enumerable.Range(0, code.Size).SelectMany(y => Enumerable.Range(0, code.Size).Select(x => code.IsDark(x, y))).ToArray();
}
