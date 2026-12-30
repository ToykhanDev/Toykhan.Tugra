using ZXing;

namespace Toykhan.Tugra.Tests;

// What the library writes is read back by an independent reader, which has to give the same text.
public class LinearReadBackTests
{
    // Three pixels a module: the longest text here is some 15,000 pixels wide at ten, near the limit of an image.
    private static readonly PngOptions Pixels = new() { ModulePixels = 3 };

    [Fact]
    public void Code128_reads_back()
    {
        string[] texts =
        [
            "KTB-2026-00042",
            "Raf 12\tKoli 3",
            // Code set C alone, and into and out of it, with an odd number of digits too.
            "12345678",
            "1234567",
            "AB123456CD",
            "shelf 1234567 b",
            // A single character of the other code set, in each direction: SHIFT. Several of them: a change of the set.
            "ab\tcd",
            "\t\nA\r\nb\t\r",
            "lower\t\t\tUPPER",
            "\0\t\n\r ORDER",
            // Every control character, DEL, every printable character, and all of ASCII in one.
            string.Concat(Enumerable.Range(0, 32).Select(i => (char)i)) + (char)127,
            string.Concat(Enumerable.Range(32, 95).Select(i => (char)i)),
            string.Concat(Enumerable.Range(0, 128).Select(i => (char)i)),
            // 80 characters.
            "Order KTB-2026-00042: 3 books, shelf B-12, box 000123456789; ring the bell twice",
        ];
        Assert.Equal(80, texts[^1].Length);
        var symbols = new HashSet<int>();
        var failures = new List<string>();

        foreach (var text in texts)
        {
            var code = Code128.Encode(text);
            // The start is the first symbol; the check symbol, which may have any value, is left out with the stop.
            symbols.UnionWith(code.Symbols.SkipLast(2));

            if (IndependentReader.Difference(code.ToPng(Pixels), BarcodeFormat.CODE_128, text, "Code 128") is string failure)
            {
                failures.Add(failure);
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
        // SHIFT, the changes to the code sets C, B and A, and the three starts are all among the symbols that were read.
        Assert.Subset(symbols, new HashSet<int> { 98, 99, 100, 101, 103, 104, 105 });
    }

    // Each first digit, which sets the parities of the left half, and twelve digits that differ.
    [Fact]
    public void Ean13_reads_back()
    {
        string[] numbers =
        [
            "012345678901", "123456789012", "234567890123", "345678901234", "456789012345",
            "567890123456", "678901234567", "789012345678", "890123456789", "978605000000",
        ];
        Assert.Equal(10, numbers.Select(number => number[0]).Distinct().Count());
        var failures = new List<string>();

        foreach (var number in numbers)
        {
            var code = Ean13.Encode(number);

            if (IndependentReader.Difference(code.ToPng(Pixels), BarcodeFormat.EAN_13, code.Text, "EAN-13") is string failure)
            {
                failures.Add(failure);
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }
}
