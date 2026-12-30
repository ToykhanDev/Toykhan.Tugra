using System.Text;
using Net.Codecrete.QrCodeGenerator;
using EncodingInfo = Net.Codecrete.QrCodeGenerator.EncodingInfo;
using Reference = Net.Codecrete.QrCodeGenerator.QrCode;

namespace Toykhan.Tugra.Tests;

// Net.Codecrete.QrCodeGenerator is an independent encoder, used here as a black box through its public API. Given the same version, level and
// mask, and data that both write as one segment of the same mode, it must give the same symbol, module for module.
public class CodecreteComparisonTests
{
    // Every byte that neither a numeric nor an alphanumeric segment can hold, so that any run of them is one byte segment.
    private static readonly byte[] BytesOnly =
        Enumerable.Range(0, 256).Select(value => (byte)value)
            .Where(value => !"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:".Contains((char)value))
            .ToArray();

    // As many random bytes as the symbol holds, so that the blocks of the two groups are filled and interleaved.
    [Fact]
    public void Every_version_and_level_matches_the_black_box()
    {
        for (var version = 1; version <= 40; version++)
        {
            foreach (var level in Enum.GetValues<QrErrorCorrection>())
            {
                var data = Bytes(Capacity(version, level), (4 * version) + (int)level);

                AssertSame(data, version, level, ((4 * version) + (int)level) % 8);
            }
        }
    }

    // Half as many bytes as the symbol holds, so that there is a terminator and padding.
    [Theory]
    [InlineData(1, QrErrorCorrection.Medium)]
    [InlineData(7, QrErrorCorrection.Quartile)]
    [InlineData(40, QrErrorCorrection.High)]
    public void Every_mask_matches_the_black_box(int version, QrErrorCorrection level)
    {
        var data = Bytes(Capacity(version, level) / 2, version);

        for (var mask = 0; mask < 8; mask++)
        {
            AssertSame(data, version, level, mask);
        }
    }

    // Versions 1, 10 and 27 are the first of each width of the character count. A group of digits takes the bits of its length, whatever its
    // value, so groups that start with zeros are among them.
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(27)]
    public void Numeric_and_alphanumeric_segments_match_the_black_box(int version)
    {
        (string Text, QrMode Mode, DataSegmentMode ReferenceMode)[] cases =
        [
            ("001002003", QrMode.Numeric, DataSegmentMode.Numeric),
            ("0000", QrMode.Numeric, DataSegmentMode.Numeric),
            ("007", QrMode.Numeric, DataSegmentMode.Numeric),
            ("00", QrMode.Numeric, DataSegmentMode.Numeric),
            ("8675309012345678", QrMode.Numeric, DataSegmentMode.Numeric),
            ("HELLO WORLD", QrMode.Alphanumeric, DataSegmentMode.Alphanumeric),
            ("SHELF B-12: $4.5+7%*", QrMode.Alphanumeric, DataSegmentMode.Alphanumeric),
        ];

        foreach (var (text, mode, referenceMode) in cases)
        {
            Assert.Equal([new QrSegment(mode, 0, text.Length)], QrSegmenter.Split(Encoding.ASCII.GetBytes(text), version));

            var expected = ReferenceCode(text, Encoding.Latin1, referenceMode, version, QrErrorCorrection.Medium, 2);
            var actual = QrCode.Encode(text, new QrOptions { MinVersion = version, MaxVersion = version, Mask = 2 });

            AssertModules(expected, actual, text);
        }
    }

    // The text goes to the reference as UTF-8 without an ECI header, as this library writes it.
    [Fact]
    public void Turkish_text_matches_the_black_box()
    {
        const string text = "Çağlayan Kitabevi";

        var expected = ReferenceCode(text, Encoding.UTF8, DataSegmentMode.Binary, 2, QrErrorCorrection.Medium, 4);
        var actual = QrCode.Encode(text, new QrOptions { Mask = 4 });

        AssertModules(expected, actual, text);
    }

    // The diagnostics of the reference give its penalties of each mask. Its scores of rules 1, 2 and 4 are those of this library without the
    // finders and separators, which are the same in every symbol: 132 for rule 1 and 36 for rule 2. So both score the symbol with the format
    // of the mask drawn. Rule 3 is not compared: the reference counts other patterns than the two of the tutorial.
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(27)]
    public void Rules_1_2_and_4_match_the_black_box_apart_from_the_finders(int version)
    {
        var text = Encoding.Latin1.GetString(Bytes(Capacity(version, QrErrorCorrection.Medium) / 2, version));

        for (var mask = 0; mask < 8; mask++)
        {
            var info = new EncodingInfo { ForcedDataMask = mask };
            ReferenceCode(text, Encoding.Latin1, DataSegmentMode.Binary, version, QrErrorCorrection.Medium, info);
            var matrix = QrCode.Encode(Encoding.Latin1.GetBytes(text), new QrOptions { MinVersion = version, MaxVersion = version, Mask = mask })
                .Matrix;
            var penalties = info.Penalties[mask];

            Assert.Equal(penalties.HorizontalStreaks + penalties.VerticalStreaks + 132, QrPenalty.Rule1(matrix));
            Assert.Equal(penalties.Blocks + 36, QrPenalty.Rule2(matrix));
            Assert.Equal(penalties.ColorBalance, QrPenalty.Rule4(matrix));
        }
    }

    // The bytes that a byte segment of the whole symbol holds: after its four bits of mode and its character count.
    private static int Capacity(int version, QrErrorCorrection level) =>
        ((8 * QrTables.Blocks(version, level).DataCodewords) - 4 - QrTables.CharacterCountBits(QrMode.Byte, version)) / 8;

    private static byte[] Bytes(int length, int seed)
    {
        var random = new Random(seed);
        return Enumerable.Range(0, length).Select(_ => BytesOnly[random.Next(BytesOnly.Length)]).ToArray();
    }

    private static void AssertSame(byte[] data, int version, QrErrorCorrection level, int mask)
    {
        // Latin-1 gives the reference every byte as it is.
        var expected = ReferenceCode(Encoding.Latin1.GetString(data), Encoding.Latin1, DataSegmentMode.Binary, version, level, mask);
        var options = new QrOptions { ErrorCorrection = level, MinVersion = version, MaxVersion = version, Mask = mask };
        var actual = QrCode.Encode(data, options);

        Assert.Equal(version, actual.Version);
        Assert.Equal(level, actual.ErrorCorrection);
        Assert.Equal(mask, actual.Mask);
        AssertModules(expected, actual, $"{version}-{level}, mask {mask}");
    }

    private static Reference ReferenceCode(
        string text, Encoding encoding, DataSegmentMode mode, int version, QrErrorCorrection level, int mask) =>
        ReferenceCode(text, encoding, mode, version, level, new EncodingInfo { ForcedDataMask = mask });

    // The reference chooses the segments itself; that it took one segment of the expected mode is checked.
    private static Reference ReferenceCode(
        string text, Encoding encoding, DataSegmentMode mode, int version, QrErrorCorrection level, EncodingInfo info)
    {
        var ecc = level switch
        {
            QrErrorCorrection.Low => Reference.Ecc.Low,
            QrErrorCorrection.Medium => Reference.Ecc.Medium,
            QrErrorCorrection.Quartile => Reference.Ecc.Quartile,
            _ => Reference.Ecc.High,
        };
        var code = Reference.EncodeTextAdvanced(
            text, ecc, boostEcl: false, minVersion: version, maxVersion: version, eci: ECI.None, encoding: encoding, encodingInfo: info);

        Assert.Equal(mode, Assert.Single(info.DataSegments).Mode);
        return code;
    }

    private static void AssertModules(Reference expected, QrCode actual, string what)
    {
        Assert.Equal(expected.Size, actual.Size);
        for (var y = 0; y < actual.Size; y++)
        {
            for (var x = 0; x < actual.Size; x++)
            {
                if (expected.GetModule(x, y) != actual.IsDark(x, y))
                {
                    Assert.Fail($"{what}: the module ({x},{y}) differs");
                }
            }
        }
    }
}
