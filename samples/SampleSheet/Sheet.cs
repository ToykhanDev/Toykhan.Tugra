using System.Net;
using System.Text;
using Toykhan.Tugra;

namespace Toykhan.Tugra.Samples;

/// <summary>A code of the sample sheet: a QR code or a linear barcode, and the text that a reader has to give for it.</summary>
internal sealed record SheetItem(string Name, string Title, string Text, QrCode? Qr = null, LinearBarcode? Bars = null)
{
    /// <summary>The code as SVG, with a physical size: 0.5 mm for a module of a QR code and 0.33 mm for one of a barcode.</summary>
    internal string Svg() =>
        Qr?.ToSvg(new SvgOptions { ModuleSize = 0.5 }) ?? Bars!.ToSvg(new SvgOptions { ModuleSize = 0.33 });

    /// <summary>The code as PNG, with the default options.</summary>
    internal byte[] Png() => Qr?.ToPng() ?? Bars!.ToPng();
}

/// <summary>The sample sheet of an invented bookshop.</summary>
internal static class Sheet
{
    private const string Order = "Harbour Street Bookshop, order 1024: 3 books on shelf B-12. Please collect them before Friday.";

    // 400 characters, which take a symbol of version 10 or above.
    private const string OrderNote =
        "Order note for Harbour Street Bookshop. Please wrap the three atlases in brown paper and tie them with green string. "
        + "The poetry collection goes on top, with the gift card inside its front cover. Keep the parcel on shelf B-12 until "
        + "Friday, then move it to the counter. If nobody has collected it by closing time, put it back in the storeroom and "
        + "write the date on the label. Thank you, and good luck!!";

    /// <summary>The codes of the sheet, from top to bottom.</summary>
    internal static IReadOnlyList<SheetItem> Items() =>
    [
        Qr("level-low", "QR code, error correction Low", Order, QrErrorCorrection.Low),
        Qr("level-medium", "QR code, error correction Medium", Order, QrErrorCorrection.Medium),
        Qr("level-quartile", "QR code, error correction Quartile", Order, QrErrorCorrection.Quartile),
        Qr("level-high", "QR code, error correction High", Order, QrErrorCorrection.High),
        Qr("order-note", "QR code, a note of 400 characters", OrderNote),
        Qr("arabic-title", "QR code, the title of a book in Arabic", "حديقة الكتب الصغيرة"),
        Qr("emoji-note", "QR code, a note with emoji", "Your order is ready 📚✨ Enjoy your reading! 🎁"),
        Qr("digits", "QR code, 30 digits", "000123456789012345678901234567"),
        Qr("link", "QR code, a link", "https://example.com/kitap/9786050000000"),
        Barcode("code128-order", "Code 128, an order number", Code128.Encode("KTB-2026-00042")),
        Barcode("code128-tab", "Code 128, a shelf and a box with a tab between them", Code128.Encode("Raf 12\tKoli 3")),
        Barcode("ean13", "EAN-13, the number of a book; the digits are not drawn", Ean13.Encode("978605000000")),
    ];

    /// <summary>Writes <c>sample-sheet.html</c> and a PNG of each code to a folder, which is made when it is not there.</summary>
    internal static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        var html = new StringBuilder(
            """
            <!doctype html>
            <meta charset="utf-8">
            <title>Tugra sample sheet</title>
            <style>
              body { font-family: sans-serif; margin: 2em; background: #fff; color: #000; }
              figure { margin: 0 0 4em; break-inside: avoid; }
              svg { max-width: 100%; height: auto; }
              code { white-space: pre-wrap; overflow-wrap: anywhere; }
            </style>
            <h1>Tugra sample sheet</h1>
            <p>Scan each code and compare what is read with the text under it. In that text, \t stands for a tab.</p>

            """.ReplaceLineEndings("\n"));

        foreach (var item in Items())
        {
            File.WriteAllBytes(Path.Combine(folder, item.Name + ".png"), item.Png());

            var expected = WebUtility.HtmlEncode(item.Text.Replace("\t", "\\t", StringComparison.Ordinal));
            html.Append("<figure>\n<h2>").Append(WebUtility.HtmlEncode(item.Title)).Append("</h2>\n")
                .Append(item.Svg())
                .Append("<figcaption><code dir=\"auto\">").Append(expected).Append("</code></figcaption>\n</figure>\n");
        }

        File.WriteAllText(Path.Combine(folder, "sample-sheet.html"), html.ToString());
    }

    private static SheetItem Qr(string name, string title, string text, QrErrorCorrection level = QrErrorCorrection.Medium) =>
        new(name, title, text, Qr: QrCode.Encode(text, new QrOptions { ErrorCorrection = level }));

    private static SheetItem Barcode(string name, string title, LinearBarcode bars) => new(name, title, bars.Text, Bars: bars);
}
