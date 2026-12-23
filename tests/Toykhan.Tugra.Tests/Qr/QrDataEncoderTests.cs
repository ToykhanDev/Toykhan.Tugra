using System.Text;

namespace Toykhan.Tugra.Tests;

public class QrDataEncoderTests
{
    [Fact]
    public void HELLO_WORLD_1Q_data_codewords_match_the_tutorial()
    {
        byte[] expected = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236];

        Assert.Equal(expected, Codewords("HELLO WORLD", 1, QrErrorCorrection.Quartile));
    }

    [Fact]
    public void Digits_are_written_in_groups_of_three()
    {
        // The example of the tutorial: 867, 530 and 9.
        var bits = Bits(Codewords("8675309", 1, QrErrorCorrection.Medium));

        Assert.StartsWith(Join("0001", "0000000111", "1101100011", "1000010010", "1001", "0000"), bits);
    }

    [Fact]
    public void A_group_with_leading_zeros_keeps_the_width_of_its_size()
    {
        // The reader knows from the count alone how many bits each group has, so 007 takes ten like any three digits.
        var bits = Bits(Codewords("00701205", 1, QrErrorCorrection.Medium));

        Assert.StartsWith(Join("0001", "0000001000", "0000000111", "0000001100", "0000101", "0000"), bits);
    }

    [Fact]
    public void Byte_mode_writes_the_bytes_as_they_are()
    {
        byte[] bytes = [0x48, 0x65, 0x6c, 0x6c, 0x6f, 0x2c, 0x20, 0x77, 0x6f, 0x72, 0x6c, 0x64, 0x21];

        var bits = Bits(Codewords("Hello, world!", 1, QrErrorCorrection.Medium));

        Assert.StartsWith(Join("0100", "00001101", Bits(bytes), "0000"), bits);
    }

    [Fact]
    public void Segments_follow_one_another_in_the_bit_stream()
    {
        QrSegment[] segments = [new(QrMode.Byte, 0, 1), new(QrMode.Numeric, 1, 3), new(QrMode.Alphanumeric, 4, 1)];

        var bits = Bits(QrDataEncoder.DataCodewords("a123:"u8, segments, 1, QrErrorCorrection.Medium));

        Assert.StartsWith(Join("0100", "00000001", "01100001", "0001", "0000000011", "0001111011", "0010", "000000001", "101100", "0000"), bits);
    }

    [Theory]
    [InlineData(10, "a", "0100", "0000000000000001", "01100001")]
    [InlineData(10, "1", "0001", "000000000001", "0001")]
    [InlineData(27, "1", "0001", "00000000000001", "0001")]
    [InlineData(27, "A", "0010", "0000000000001", "001010")]
    public void The_character_count_has_the_width_of_the_version(int version, string text, string mode, string count, string payload)
    {
        var bits = Bits(Codewords(text, version, QrErrorCorrection.Medium));

        Assert.StartsWith(Join(mode, count, payload, "0000"), bits);
    }

    [Fact]
    public void Padding_alternates_after_the_terminator()
    {
        byte[] expected = [0, 0xEC, 0x11, 0xEC, 0x11, 0xEC, 0x11, 0xEC, 0x11];

        Assert.Equal(expected, QrDataEncoder.DataCodewords([], [], 1, QrErrorCorrection.High));
    }

    [Fact]
    public void A_terminator_that_crosses_a_codeword_fills_it_with_zeros()
    {
        // 21 bits of data: the four bits of the terminator end in the fourth codeword, which is completed with zeros.
        var codewords = Codewords("12", 1, QrErrorCorrection.Low);

        byte[] expected = [0x10, 0x08, 0x60, 0x00, 0xEC, 0x11, 0xEC];
        Assert.Equal(expected, codewords[..7]);
    }

    [Fact]
    public void Data_that_fills_the_symbol_has_no_terminator_and_no_padding()
    {
        // 34 digits are the 128 bits of the 16 codewords; the last codeword holds the end of 111 and the last 1.
        var codewords = Codewords(new string('1', 34), 1, QrErrorCorrection.Medium);

        Assert.Equal(16, codewords.Length);
        Assert.Equal(0xF1, codewords[^1]);
    }

    [Fact]
    public void A_terminator_is_cut_short_at_the_end_of_the_symbol()
    {
        // 17 digits are 71 of the 72 bits: the seven bits of the last two, 0001011, leave one zero for the terminator.
        var codewords = Codewords(new string('1', 17), 1, QrErrorCorrection.High);

        Assert.Equal(9, codewords.Length);
        Assert.EndsWith("00010110", Bits(codewords));
    }

    [Fact]
    public void Data_that_does_not_fit_is_refused_and_not_cut()
    {
        var error = Assert.Throws<ArgumentException>(
            () => QrDataEncoder.DataCodewords(new byte[18], [new(QrMode.Byte, 0, 18)], 1, QrErrorCorrection.Low));

        Assert.Equal("segments", error.ParamName);
    }

    [Theory]
    [InlineData("8675309")]
    [InlineData("HELLO WORLD")]
    [InlineData("Order 1024: 3 books, shelf B-12")]
    public void BitLength_is_what_DataCodewords_writes(string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        var segments = QrSegmenter.Split(data, 5);

        var codewords = QrDataEncoder.DataCodewords(data, segments, 5, QrErrorCorrection.Low);
        var length = QrDataEncoder.BitLength(data, segments, 5);

        // After the data come the terminator, the zeros up to the codeword and then the first padding codeword.
        Assert.Equal(0xEC, codewords[(length + 4 + 7) / 8]);
    }

    [Fact]
    public void A_bit_length_beyond_an_int_does_not_wrap()
    {
        QrSegment[] segments = [new(QrMode.Byte, 0, int.MaxValue)];

        Assert.Equal(int.MaxValue, QrDataEncoder.BitLength([], segments, 40));
    }

    [Fact]
    public void A_byte_more_than_version_9_holds_goes_to_version_10()
    {
        Assert.Equal(9, ChooseBytes(180, QrErrorCorrection.Medium).Version);
        Assert.Equal(10, ChooseBytes(181, QrErrorCorrection.Medium).Version);
    }

    [Fact]
    public void A_byte_more_than_version_26_holds_goes_to_version_27()
    {
        Assert.Equal(26, ChooseBytes(1059, QrErrorCorrection.Medium).Version);
        Assert.Equal(27, ChooseBytes(1060, QrErrorCorrection.Medium).Version);
    }

    // The count of a numeric segment widens at versions 10 and 27, so there the bits of the same digits must be counted again.
    [Theory]
    [InlineData(10, 513)]
    [InlineData(27, 2701)]
    public void The_bits_are_counted_with_the_headers_of_each_version(int version, int digits)
    {
        var longest = Encoding.ASCII.GetBytes(new string('1', digits));
        var tooLong = Encoding.ASCII.GetBytes(new string('1', digits + 1));

        Assert.Equal(version, QrDataEncoder.Choose(longest, QrErrorCorrection.Medium, 1, 40, "data").Version);
        Assert.Equal(version + 1, QrDataEncoder.Choose(tooLong, QrErrorCorrection.Medium, 1, 40, "data").Version);
    }

    [Fact]
    public void Nothing_fits_the_smallest_version_without_segments()
    {
        var (version, segments) = QrDataEncoder.Choose([], QrErrorCorrection.High, 1, 40, "data");

        Assert.Equal(1, version);
        Assert.Empty(segments);
    }

    [Fact]
    public void MinVersion_is_respected()
    {
        var (version, segments) = QrDataEncoder.Choose("1"u8, QrErrorCorrection.Medium, 5, 40, "data");

        Assert.Equal(5, version);
        Assert.Equal([new QrSegment(QrMode.Numeric, 0, 1)], segments);
    }

    [Fact]
    public void The_segments_are_those_of_the_chosen_version()
    {
        // Seven digits between letters are worth a segment of their own up to version 9, but not from version 10, where headers are longer.
        var data = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("abc1234567", 30)) + "abc");

        var (version, segments) = QrDataEncoder.Choose(data, QrErrorCorrection.Medium, 1, 40, "data");

        Assert.Equal(13, version);
        Assert.Equal([new QrSegment(QrMode.Byte, 0, 303)], segments);
        Assert.Equal(61, QrSegmenter.Split(data, 9).Count);
    }

    [Fact]
    public void Too_much_data_names_its_size_and_the_limit()
    {
        var error = Assert.Throws<ArgumentException>(() => ChooseBytes(2954, QrErrorCorrection.Low));

        Assert.Equal("data", error.ParamName);
        Assert.StartsWith(
            "The data is 2954 bytes and needs 23652 bits; a QR code of version 40 at level Low holds 23648 bits.", error.Message);
    }

    [Fact]
    public void The_limit_named_is_that_of_the_largest_version_allowed()
    {
        var data = new byte[181];

        var error = Assert.Throws<ArgumentException>(() => QrDataEncoder.Choose(data, QrErrorCorrection.Medium, 1, 9, "text"));

        Assert.Equal("text", error.ParamName);
        Assert.StartsWith("The data is 181 bytes and needs 1460 bits; a QR code of version 9 at level Medium holds 1456 bits.", error.Message);
    }

    private static byte[] Codewords(string text, int version, QrErrorCorrection level)
    {
        var data = Encoding.UTF8.GetBytes(text);
        return QrDataEncoder.DataCodewords(data, QrSegmenter.Split(data, version), version, level);
    }

    private static (int Version, IReadOnlyList<QrSegment> Segments) ChooseBytes(int length, QrErrorCorrection level) =>
        QrDataEncoder.Choose(Encoding.ASCII.GetBytes(new string('a', length)), level, 1, 40, "data");

    private static string Bits(byte[] codewords) => string.Concat(codewords.Select(codeword => Convert.ToString(codeword, 2).PadLeft(8, '0')));

    private static string Join(params string[] parts) => string.Concat(parts);
}
