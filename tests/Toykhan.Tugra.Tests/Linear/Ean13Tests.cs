using System.Text;

namespace Toykhan.Tugra.Tests;

public class Ean13Tests
{
    // The L, G and R columns of the published table of the digits, as bits: 1 is a bar and 0 a space.
    private static readonly string[] PublishedL =
        ["0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011"];

    private static readonly string[] PublishedG =
        ["0100111", "0110011", "0011011", "0100001", "0011101", "0111001", "0000101", "0010001", "0001001", "0010111"];

    private static readonly string[] PublishedR =
        ["1110010", "1100110", "1101100", "1000010", "1011100", "1001110", "1010000", "1000100", "1001000", "1110100"];

    [Fact]
    public void R_is_the_complement_of_L_and_G_is_R_reversed()
    {
        for (var digit = 0; digit < 10; digit++)
        {
            var left = Bits(Ean13Table.L(digit));
            var right = Bits(Ean13Table.R(digit));
            var even = Bits(Ean13Table.G(digit));

            Assert.Equal(string.Concat(left.Select(bit => bit == '0' ? '1' : '0')), right);
            Assert.Equal(string.Concat(right.Reverse()), even);
            Assert.Equal(PublishedL[digit], left);
            Assert.Equal(PublishedG[digit], even);
            Assert.Equal(PublishedR[digit], right);
        }

        static string Bits(int pattern) => Convert.ToString(pattern, 2).PadLeft(7, '0');
    }

    [Theory]
    [InlineData("400638133393", "4006381333931")]
    [InlineData("978605000000", "9786050000009")]
    // A weighted sum that is a multiple of ten gives 0 and not 10.
    [InlineData("000000000000", "0000000000000")]
    [InlineData("710000000000", "7100000000000")]
    public void The_check_digit_of_the_published_example(string digits, string complete)
    {
        Assert.Equal(complete, Ean13.Encode(digits).Text);
        Assert.Equal(complete, Ean13.Encode(complete).Text);
    }

    [Fact]
    public void Widths_of_the_published_example_match_the_tables()
    {
        // The first digit 4 gives LGLLGG.
        var expected = "101"
            + "0001101" + "0100111" + "0101111" + "0111101" + "0001001" + "0110011"
            + "01010"
            + "1000010" + "1000010" + "1000010" + "1110100" + "1000010" + "1100110"
            + "101";

        Assert.Equal(expected, Modules(Ean13.Encode("4006381333931")));
        Assert.Equal(expected, Modules(Ean13.Encode("400638133393")));
    }

    // The published parity of the left half for each first digit.
    [Theory]
    [InlineData('0', "LLLLLL")]
    [InlineData('1', "LLGLGG")]
    [InlineData('2', "LLGGLG")]
    [InlineData('3', "LLGGGL")]
    [InlineData('4', "LGLLGG")]
    [InlineData('5', "LGGLLG")]
    [InlineData('6', "LGGGLL")]
    [InlineData('7', "LGLGLG")]
    [InlineData('8', "LGLGGL")]
    [InlineData('9', "LGGLGL")]
    public void The_first_digit_chooses_the_parity_of_the_left_half(char first, string parity)
    {
        // Across the two numbers every digit stands in the left half and in the right half.
        foreach (var rest in new[] { "01234567890", "56789012345" })
        {
            var code = Ean13.Encode(first + rest);
            var modules = Modules(code);
            var text = code.Text;

            for (var k = 0; k < 6; k++)
            {
                var table = parity[k] == 'L' ? PublishedL : PublishedG;
                Assert.Equal(table[text[1 + k] - '0'], modules.Substring(3 + (7 * k), 7));
                Assert.Equal(PublishedR[text[7 + k] - '0'], modules.Substring(50 + (7 * k), 7));
            }
        }
    }

    [Fact]
    public void Thirteen_digits_with_a_wrong_check_digit_are_refused()
    {
        var error = Assert.Throws<ArgumentException>(() => Ean13.Encode("4006381333932"));

        Assert.Equal("digits", error.ParamName);
        Assert.StartsWith("The check digit 2 is wrong; it should be 1.", error.Message);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("4", 1)]
    [InlineData("40063813339", 11)]
    [InlineData("40063813339310", 14)]
    public void Empty_eleven_and_fourteen_digits_are_refused(string digits, int count)
    {
        var error = Assert.Throws<ArgumentException>(() => Ean13.Encode(digits));

        Assert.Equal("digits", error.ParamName);
        Assert.StartsWith($"An EAN-13 symbol needs 12 or 13 digits; the text has {count}.", error.Message);
    }

    [Fact]
    public void Arabic_Indic_digits_are_refused()
    {
        // 400638133393 in Arabic-Indic digits, which char.IsDigit accepts.
        var digits = string.Concat("400638133393".Select(digit => (char)(0x0660 + digit - '0')));

        var error = Assert.Throws<ArgumentException>(() => Ean13.Encode(digits));

        Assert.Equal("digits", error.ParamName);
        Assert.StartsWith("The character U+0664 at index 0 is not a digit from 0 to 9.", error.Message);
    }

    [Fact]
    public void A_character_that_is_not_a_digit_is_refused_with_its_index()
    {
        (string Text, string Character, int Index)[] cases =
        [
            ("978-605000000", "U+002D", 3),
            (" 400638133393", "U+0020", 0),
            ("40063813339X", "U+0058", 11),
            ("4006/", "U+002F", 4),
            ("4006:", "U+003A", 4),
            ("40\U0001F4DA", "U+1F4DA", 2),
            ("40" + (char)0xD83D, "U+D83D", 2),
        ];

        foreach (var (text, character, index) in cases)
        {
            var error = Assert.Throws<ArgumentException>(() => Ean13.Encode(text));

            Assert.Equal("digits", error.ParamName);
            Assert.StartsWith($"The character {character} at index {index} is not a digit from 0 to 9.", error.Message);
        }
    }

    [Fact]
    public void No_digits_are_refused()
    {
        var error = Assert.Throws<ArgumentNullException>(() => Ean13.Encode(null!));

        Assert.Equal("digits", error.ParamName);
    }

    [Fact]
    public void Digits_are_where_the_reader_expects_them()
    {
        var code = Ean13.Encode("400638133393");

        Assert.Equal("4006381333931", string.Concat(code.Digits.Select(digit => digit.Digit)));
        Assert.Equal(new[] { -9, 3, 10, 17, 24, 31, 38, 50, 57, 64, 71, 78, 85 }, code.Digits.Select(digit => digit.Module));
        Assert.Equal(new Ean13Digit('4', -9), code.Digits[0]);
    }

    [Fact]
    public void The_digits_cannot_be_changed()
    {
        var digits = Assert.IsAssignableFrom<IList<Ean13Digit>>(Ean13.Encode("400638133393").Digits);

        Assert.True(digits.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => digits[0] = default);
    }

    [Theory]
    [InlineData("400638133393")]
    [InlineData("978605000000")]
    [InlineData("000000000000")]
    public void The_pattern_has_95_modules(string digits)
    {
        LinearBarcode code = Ean13.Encode(digits);

        Assert.Equal(95, code.ModuleCount);
        Assert.Equal(95, code.Widths.Sum());
        // Three guards with 3, 5 and 3 widths and twelve digits with 4 each.
        Assert.Equal(59, code.Widths.Count);
        Assert.All(code.Widths, width => Assert.InRange(width, 1, 4));
    }

    [Fact]
    public void The_quiet_zones_are_eleven_and_seven_modules()
    {
        var code = Ean13.Encode("978605000000");

        Assert.Equal(11, code.QuietZoneLeft);
        Assert.Equal(7, code.QuietZoneRight);
    }

    // The bars and the spaces as bits, the first width being a bar.
    private static string Modules(LinearBarcode code)
    {
        var modules = new StringBuilder();
        for (var i = 0; i < code.Widths.Count; i++)
        {
            modules.Append(i % 2 == 0 ? '1' : '0', code.Widths[i]);
        }

        return modules.ToString();
    }
}
