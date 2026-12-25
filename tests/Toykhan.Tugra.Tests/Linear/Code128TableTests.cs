namespace Toykhan.Tugra.Tests;

public class Code128TableTests
{
    private const int Stop = 106;

    // The "Pattern" column of the table of the article "Code 128" of the English Wikipedia, one bit for a module and 1 for a bar, with the stop
    // pattern of 13 modules for value 106. The library has the widths, which are another column of that table.
    private static readonly string[] PublishedPatterns =
    [
        "11011001100", "11001101100", "11001100110", "10010011000", "10010001100", "10001001100", // 0
        "10011001000", "10011000100", "10001100100", "11001001000", "11001000100", "11000100100", // 6
        "10110011100", "10011011100", "10011001110", "10111001100", "10011101100", "10011100110", // 12
        "11001110010", "11001011100", "11001001110", "11011100100", "11001110100", "11101101110", // 18
        "11101001100", "11100101100", "11100100110", "11101100100", "11100110100", "11100110010", // 24
        "11011011000", "11011000110", "11000110110", "10100011000", "10001011000", "10001000110", // 30
        "10110001000", "10001101000", "10001100010", "11010001000", "11000101000", "11000100010", // 36
        "10110111000", "10110001110", "10001101110", "10111011000", "10111000110", "10001110110", // 42
        "11101110110", "11010001110", "11000101110", "11011101000", "11011100010", "11011101110", // 48
        "11101011000", "11101000110", "11100010110", "11101101000", "11101100010", "11100011010", // 54
        "11101111010", "11001000010", "11110001010", "10100110000", "10100001100", "10010110000", // 60
        "10010000110", "10000101100", "10000100110", "10110010000", "10110000100", "10011010000", // 66
        "10011000010", "10000110100", "10000110010", "11000010010", "11001010000", "11110111010", // 72
        "11000010100", "10001111010", "10100111100", "10010111100", "10010011110", "10111100100", // 78
        "10011110100", "10011110010", "11110100100", "11110010100", "11110010010", "11011011110", // 84
        "11011110110", "11110110110", "10101111000", "10100011110", "10001011110", "10111101000", // 90
        "10111100010", "11110101000", "11110100010", "10111011110", "10111101110", "11101011110", // 96
        "11110101110", "11010000100", "11010010000", "11010011100", "1100011101011", // 102
    ];

    [Fact]
    public void Every_symbol_has_eleven_modules_and_an_even_bar_sum()
    {
        for (var value = 0; value < Stop; value++)
        {
            var widths = Code128Table.Widths(value).ToArray();

            Assert.Equal(6, widths.Length);
            Assert.All(widths, width => Assert.InRange(width, 1, 4));
            Assert.Equal(11, widths.Sum(width => width));
            Assert.Equal(0, (widths[0] + widths[2] + widths[4]) % 2);
        }

        var stop = Code128Table.Widths(Stop).ToArray();
        Assert.Equal(7, stop.Length);
        Assert.All(stop, width => Assert.InRange(width, 1, 4));
        Assert.Equal(13, stop.Sum(width => width));
    }

    [Fact]
    public void All_107_patterns_are_different()
    {
        var patterns = Enumerable.Range(0, Stop + 1).Select(value => string.Concat(Code128Table.Widths(value).ToArray())).ToHashSet();

        Assert.Equal(107, patterns.Count);
    }

    [Fact]
    public void Pattern_0_and_the_stop_match_the_table()
    {
        Assert.Equal(new byte[] { 2, 1, 2, 2, 2, 2 }, Code128Table.Widths(0).ToArray());
        Assert.Equal(new byte[] { 2, 3, 3, 1, 1, 1, 2 }, Code128Table.Widths(Stop).ToArray());
    }

    [Fact]
    public void Every_pattern_is_that_of_the_published_bits()
    {
        Assert.Equal(107, PublishedPatterns.Length);
        for (var value = 0; value <= Stop; value++)
        {
            var bits = string.Concat(Code128Table.Widths(value).ToArray().Select((width, i) => new string(i % 2 == 0 ? '1' : '0', width)));

            Assert.True(bits == PublishedPatterns[value], $"Value {value}: {bits} is not {PublishedPatterns[value]}.");
        }
    }
}
