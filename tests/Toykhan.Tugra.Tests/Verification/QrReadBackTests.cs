using System.Text;
using ZXing;

namespace Toykhan.Tugra.Tests;

// What the library writes is read back by an independent reader, which has to give the same text.
public class QrReadBackTests
{
    // Each symbol holds as many bytes as it can. Two pixels a module, the smallest image that is still easy to read.
    [Fact]
    public void Every_version_and_level_reads_back()
    {
        var failures = new List<string>();
        var symbols = 0;
        for (var version = 1; version <= 40; version++)
        {
            foreach (var level in Enum.GetValues<QrErrorCorrection>())
            {
                var options = new QrOptions { ErrorCorrection = level, MinVersion = version, MaxVersion = version };
                var capacity = ((8 * QrTables.Blocks(version, level).DataCodewords) - 4
                    - QrTables.CharacterCountBits(QrMode.Byte, version)) / 8;
                var text = BookshopText.OfLength(capacity, (4 * version) + (int)level);
                Assert.Throws<ArgumentException>(() => QrCode.Encode(text + "x", options));

                var png = QrCode.Encode(text, options).ToPng(new PngOptions { ModulePixels = 2 });

                failures.AddRange(Failures(png, text, $"{version}-{level}"));
                symbols++;
            }
        }

        Assert.Equal(160, symbols);
        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    // 40-L, the largest symbol, filled with one segment of each mode.
    [Fact]
    public void Each_mode_reads_back_at_full_capacity()
    {
        (QrMode Mode, string Text)[] cases =
        [
            (QrMode.Numeric, string.Concat(Enumerable.Range(0, 7_089).Select(i => (char)('0' + (((i * 7) + (i / 10)) % 10))))),
            (QrMode.Alphanumeric, Repeated("SHELF B-12: THE BLUE ATLAS $4.50 + 7% / NO. 3 * ", 4_296)),
            (QrMode.Byte, BookshopText.OfLength(2_953)),
        ];
        var options = new QrOptions { ErrorCorrection = QrErrorCorrection.Low };
        var failures = new List<string>();

        foreach (var (mode, text) in cases)
        {
            Assert.Equal([new QrSegment(mode, 0, text.Length)], QrSegmenter.Split(Encoding.ASCII.GetBytes(text), 40));
            Assert.Throws<ArgumentException>(() => QrCode.Encode(text + text[^1], options));
            var code = QrCode.Encode(text, options);
            Assert.Equal(40, code.Version);

            failures.AddRange(Failures(code.ToPng(), text, mode.ToString()));
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public void Turkish_Arabic_and_emoji_read_back()
    {
        var failures = new List<string>();
        foreach (var text in BookshopText.Unicode)
        {
            foreach (var level in Enum.GetValues<QrErrorCorrection>())
            {
                var png = QrCode.Encode(text, new QrOptions { ErrorCorrection = level }).ToPng();

                failures.AddRange(Failures(png, text, level.ToString()));
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    // Version 1 has no alignment pattern, 7 is the first with the version written in it, and 27 has many blocks.
    [Fact]
    public void Every_mask_reads_back()
    {
        var failures = new List<string>();
        foreach (var (version, level) in new[] { (1, QrErrorCorrection.Medium), (7, QrErrorCorrection.High), (27, QrErrorCorrection.Low) })
        {
            var text = BookshopText.OfLength(7 * version, version);
            for (var mask = 0; mask < 8; mask++)
            {
                var options = new QrOptions { ErrorCorrection = level, MinVersion = version, MaxVersion = version, Mask = mask };
                var code = QrCode.Encode(text, options);
                Assert.Equal(mask, code.Mask);

                failures.AddRange(Failures(code.ToPng(), text, $"{version}-{level}, mask {mask}"));
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    // Nothing, or the one line that says what was read instead.
    private static IEnumerable<string> Failures(byte[] png, string text, string what) =>
        IndependentReader.Difference(png, BarcodeFormat.QR_CODE, text, what) is string failure ? [failure] : [];

    private static string Repeated(string part, int length) =>
        string.Concat(Enumerable.Repeat(part, (length / part.Length) + 1))[..length];
}
