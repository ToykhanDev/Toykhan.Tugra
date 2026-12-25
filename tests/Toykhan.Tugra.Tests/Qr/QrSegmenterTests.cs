using System.Text;

namespace Toykhan.Tugra.Tests;

public class QrSegmenterTests
{
    private const string AlphanumericCharacters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    private static readonly int[] OneVersionOfEveryGroup = [1, 10, 27];

    [Fact]
    public void HELLO_WORLD_is_one_alphanumeric_segment()
    {
        Assert.Equal("A11", Split("HELLO WORLD", 1));
    }

    [Fact]
    public void Digits_after_a_letter_go_to_a_numeric_segment()
    {
        Assert.Equal("B1 N13", Split("a1234567890123", 1));
    }

    [Fact]
    public void A1_stays_alphanumeric()
    {
        Assert.Equal("A2", Split("A1", 1));
    }

    [Fact]
    public void A_lone_digit_between_letters_does_not_split()
    {
        Assert.Equal("A5", Split("AB1CD", 1));
    }

    [Fact]
    public void Nothing_has_no_segment()
    {
        Assert.Empty(QrSegmenter.Split([], 1));
    }

    // Every input here has two shortest segmentations; the one expected is the one that the tie rules choose.
    [Theory]
    [InlineData("111a", 1, "B4")] // the open segment goes on rather than a new one start
    [InlineData("A1111111a", 1, "A1 N7 B1")] // a new segment follows a numeric one before an alphanumeric one
    [InlineData("aAAAAAA11111111", 10, "B1 A6 N8")] // and an alphanumeric one before a byte one
    [InlineData("A1111111", 1, "A1 N7")] // at the end, numeric before alphanumeric
    [InlineData("a111", 1, "B1 N3")] // numeric before byte
    [InlineData("aAAAAAA", 10, "B1 A6")] // alphanumeric before byte
    [InlineData("aAAAA11111", 1, "B5 N5")] // the last segments are compared in whole bits: B1 A9 is shorter only by a fraction
    public void A_tie_is_broken_in_a_fixed_order(string text, int version, string expected)
    {
        Assert.Equal(expected, Split(text, version));
    }

    [Fact]
    public void A_closed_segment_is_charged_whole_bits()
    {
        // Counted in fractions of a bit, A1 N10 B4 would look shorter, but it takes 111 bits and A14 B1 takes 110.
        Assert.Equal("A14 B1", Split("A1111111111AAAa", 1));
    }

    [Fact]
    public void The_segmentation_is_as_short_as_every_possible_split()
    {
        string[] alphabet = ["1", "A", "a", "é"];
        var random = new Random(20261223);

        for (var run = 0; run < 2000; run++)
        {
            var text = new StringBuilder();
            for (var length = random.Next(1, 9); length > 0; length--)
            {
                text.Append(alphabet[random.Next(alphabet.Length)]);
            }

            var data = Encoding.UTF8.GetBytes(text.ToString());

            Assert.All(OneVersionOfEveryGroup, version => Assert.Equal(EverySplit(data, 0, version), Length(data, version)));
        }
    }

    [Fact]
    public void The_segmentation_of_long_texts_is_as_short_as_a_search_over_segment_ends()
    {
        string[] alphabet = ["1", "A", "a", "é"];
        var random = new Random(20261224);

        for (var run = 0; run < 300; run++)
        {
            // Runs of one kind of character, long enough for a segment of their own to pay off.
            var text = new StringBuilder();
            for (var runs = random.Next(1, 16); runs > 0; runs--)
            {
                text.Insert(text.Length, alphabet[random.Next(alphabet.Length)], random.Next(1, 20));
            }

            var data = Encoding.UTF8.GetBytes(text.ToString());

            Assert.All(OneVersionOfEveryGroup, version => Assert.Equal(SegmentEnds(data, version), Length(data, version)));
        }
    }

    private static string Split(string text, int version) =>
        string.Join(' ', QrSegmenter.Split(Encoding.UTF8.GetBytes(text), version).Select(segment => $"{"NAB"[(int)segment.Mode]}{segment.Length}"));

    // The bits of the segmentation, after the check that its segments follow one another, cover the data and hold only what their mode can.
    private static int Length(byte[] data, int version)
    {
        var segments = QrSegmenter.Split(data, version);

        var next = 0;
        foreach (var segment in segments)
        {
            Assert.Equal(next, segment.Start);
            Assert.True(segment.Length > 0);
            next += segment.Length;
            Assert.All(data[segment.Start..next], value => Assert.True(Holds(segment.Mode, value)));
        }

        Assert.Equal(data.Length, next);
        return QrDataEncoder.BitLength(data, segments, version);
    }

    // Tries every split of the rest of the data into segments and every mode of each of them.
    private static int EverySplit(byte[] data, int start, int version)
    {
        if (start == data.Length)
        {
            return 0;
        }

        var best = int.MaxValue;
        foreach (var mode in new[] { QrMode.Numeric, QrMode.Alphanumeric, QrMode.Byte })
        {
            for (var end = start + 1; end <= data.Length && Holds(mode, data[end - 1]); end++)
            {
                best = Math.Min(best, SegmentBits(mode, end - start, version) + EverySplit(data, end, version));
            }
        }

        return best;
    }

    // The same search with each rest of the data searched once, so that it can take long inputs.
    private static int SegmentEnds(byte[] data, int version)
    {
        var shortest = new int[data.Length + 1];
        for (var start = data.Length - 1; start >= 0; start--)
        {
            shortest[start] = int.MaxValue;
            foreach (var mode in new[] { QrMode.Numeric, QrMode.Alphanumeric, QrMode.Byte })
            {
                for (var end = start + 1; end <= data.Length && Holds(mode, data[end - 1]); end++)
                {
                    shortest[start] = Math.Min(shortest[start], SegmentBits(mode, end - start, version) + shortest[end]);
                }
            }
        }

        return shortest[0];
    }

    private static bool Holds(QrMode mode, byte value) => mode switch
    {
        QrMode.Numeric => char.IsAsciiDigit((char)value),
        QrMode.Alphanumeric => AlphanumericCharacters.Contains((char)value),
        _ => true,
    };

    // Written here from the tutorial, so that the searches share no code with the encoder.
    private static int SegmentBits(QrMode mode, int length, int version)
    {
        var (numeric, alphanumeric, bytes) = version <= 9 ? (10, 9, 8) : version <= 26 ? (12, 11, 16) : (14, 13, 16);
        return 4 + mode switch
        {
            QrMode.Numeric => numeric + (10 * (length / 3)) + (length % 3 == 0 ? 0 : (3 * (length % 3)) + 1),
            QrMode.Alphanumeric => alphanumeric + (11 * (length / 2)) + (6 * (length % 2)),
            _ => bytes + (8 * length),
        };
    }
}
