using ZXing;
using ZXing.Common;

namespace Toykhan.Tugra.Tests;

// ZXing.Net, a reader that has nothing to do with this library, used as a black box through its public API. What it reads is always the PNG
// that the library writes, turned into gray pixels by the PNG reader of the tests.
internal static class IndependentReader
{
    // The text that is read, or null when no symbol of the format is found. Without a character set the reader guesses the encoding of the
    // bytes of a QR code itself.
    internal static string? Read(byte[] png, BarcodeFormat format, string? characterSet = "UTF-8")
    {
        var (width, height, _, luminance) = TestPng.Read(png);
        // A pure barcode is the whole image: this is for the QR code only, as the bars of the linear codes are found by their rows.
        var options = new DecodingOptions { PossibleFormats = [format], TryHarder = true, PureBarcode = format == BarcodeFormat.QR_CODE };
        if (characterSet is not null)
        {
            options.CharacterSet = characterSet;
        }

        var reader = new BarcodeReaderGeneric { Options = options };
        var source = new RGBLuminanceSource(luminance, width, height, RGBLuminanceSource.BitmapFormat.Gray8);

        return reader.Decode(source)?.Text;
    }

    // Null when the text is read back, or else what was read, so that a test can name all that fail at once.
    internal static string? Difference(byte[] png, BarcodeFormat format, string text, string what, string? characterSet = "UTF-8")
    {
        var read = Read(png, format, characterSet);

        return string.Equals(read, text, StringComparison.Ordinal) ? null : $"{what}: wrote {Visible(text)}, read {Visible(read)}";
    }

    // The characters outside printable ASCII as their code units.
    private static string Visible(string? text) =>
        text is null
            ? "nothing"
            : "\"" + string.Concat(text.Select(c => c is >= ' ' and < (char)127 ? c.ToString() : $"<{(int)c:X4}>")) + "\"";
}
