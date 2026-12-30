using System.Globalization;

namespace Toykhan.Tugra.Tests;

public class QrFormatInfoTests
{
    private static readonly QrErrorCorrection[] Levels =
        [QrErrorCorrection.Low, QrErrorCorrection.Medium, QrErrorCorrection.Quartile, QrErrorCorrection.High];

    // Thonky, "Format and Version String Tables": the strings of the levels L, M, Q, H, and for each of them of the masks 0 to 7.
    private static readonly string[] PublishedFormats =
    [
        "111011111000100", "111001011110011", "111110110101010", "111100010011101",
        "110011000101111", "110001100011000", "110110001000001", "110100101110110",
        "101010000010010", "101000100100101", "101111001111100", "101101101001011",
        "100010111111001", "100000011001110", "100111110010111", "100101010100000",
        "011010101011111", "011000001101000", "011111100110001", "011101000000110",
        "010010010110100", "010000110000011", "010111011011010", "010101111101101",
        "001011010001001", "001001110111110", "001110011100111", "001100111010000",
        "000011101100010", "000001001010101", "000110100001100", "000100000111011",
    ];

    // The same page: the strings of the versions 7 to 40.
    private static readonly string[] PublishedVersions =
    [
        "000111110010010100", "001000010110111100", "001001101010011001", "001010010011010011", "001011101111110110",
        "001100011101100010", "001101100001000111", "001110011000001101", "001111100100101000", "010000101101111000",
        "010001010001011101", "010010101000010111", "010011010100110010", "010100100110100110", "010101011010000011",
        "010110100011001001", "010111011111101100", "011000111011000100", "011001000111100001", "011010111110101011",
        "011011000010001110", "011100110000011010", "011101001100111111", "011110110101110101", "011111001001010000",
        "100000100111010101", "100001011011110000", "100010100010111010", "100011011110011111", "100100101100001011",
        "100101010000101110", "100110101001100100", "100111010101000001", "101000110001101001",
    ];

    [Fact]
    public void Format_strings_match_the_published_table()
    {
        Assert.Equal(32, PublishedFormats.Length);
        for (var i = 0; i < PublishedFormats.Length; i++)
        {
            var actual = Bits(QrFormatInfo.Format(Levels[i / 8], i % 8), 15);

            Assert.True(PublishedFormats[i] == actual, $"{Levels[i / 8]} {i % 8}: expected {PublishedFormats[i]}, got {actual}");
        }
    }

    [Fact]
    public void Version_strings_match_the_published_table()
    {
        Assert.Equal(34, PublishedVersions.Length);
        for (var version = 7; version <= 40; version++)
        {
            var actual = Bits(QrFormatInfo.Version(version), 18);

            Assert.True(PublishedVersions[version - 7] == actual, $"{version}: expected {PublishedVersions[version - 7]}, got {actual}");
        }
    }

    [Theory]
    [InlineData((QrErrorCorrection)4, 0, "level")]
    [InlineData((QrErrorCorrection)(-1), 0, "level")]
    [InlineData(QrErrorCorrection.Low, -1, "mask")]
    [InlineData(QrErrorCorrection.Low, 8, "mask")]
    public void A_format_outside_the_table_is_refused(QrErrorCorrection level, int mask, string paramName)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => QrFormatInfo.Format(level, mask));

        Assert.Equal(paramName, exception.ParamName);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(41)]
    public void A_version_without_a_version_string_is_refused(int version)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => QrFormatInfo.Version(version));

        Assert.Equal("version", exception.ParamName);
    }

    // Bits above the width of the string would make it longer than the published one.
    private static string Bits(int value, int width) => value.ToString("b", CultureInfo.InvariantCulture).PadLeft(width, '0');
}
