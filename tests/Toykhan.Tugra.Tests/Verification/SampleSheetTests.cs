using System.Net;
using Toykhan.Tugra.Samples;
using ZXing;

namespace Toykhan.Tugra.Tests;

// The sample sheet is tried with phone cameras, so its codes are read back here first.
public class SampleSheetTests
{
    [Fact]
    public void Every_code_of_the_sample_sheet_reads_back()
    {
        var failures = new List<string>();
        foreach (var item in Sheet.Items())
        {
            var format = item.Bars switch
            {
                null => BarcodeFormat.QR_CODE,
                Code128 => BarcodeFormat.CODE_128,
                _ => BarcodeFormat.EAN_13,
            };

            if (IndependentReader.Difference(item.Png(), format, item.Text, item.Name) is string failure)
            {
                failures.Add(failure);
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public void The_sample_sheet_shows_every_kind_of_code_and_text()
    {
        var items = Sheet.Items().ToDictionary(item => item.Name);

        Assert.Equal(
            [
                "level-low", "level-medium", "level-quartile", "level-high", "order-note", "arabic-title", "emoji-note", "digits", "link",
                "code128-order", "code128-tab", "ean13",
            ],
            Sheet.Items().Select(item => item.Name));

        // One text at the four levels.
        var levels = new[] { "level-low", "level-medium", "level-quartile", "level-high" }.Select(name => items[name]).ToList();
        Assert.Single(levels.Select(item => item.Text).Distinct());
        Assert.Equal(Enum.GetValues<QrErrorCorrection>(), levels.Select(item => item.Qr!.ErrorCorrection));

        Assert.Equal(400, items["order-note"].Text.Length);
        Assert.True(items["order-note"].Qr!.Version >= 10);
        Assert.Contains(items["arabic-title"].Text, c => c is >= '\U00000600' and <= '\U000006FF');
        Assert.Contains(items["emoji-note"].Text, char.IsSurrogate);
        Assert.Equal(30, items["digits"].Text.Length);
        Assert.All(items["digits"].Text, c => Assert.True(char.IsAsciiDigit(c)));
        Assert.Equal("https://example.com/kitap/9786050000000", items["link"].Text);
        Assert.Equal("KTB-2026-00042", items["code128-order"].Text);
        Assert.Equal("Raf 12\tKoli 3", items["code128-tab"].Text);
        // The check digit is added to the twelve digits that are given.
        Assert.Equal("9786050000009", items["ean13"].Text);
        Assert.IsType<Ean13>(items["ean13"].Bars);
    }

    [Fact]
    public void The_sample_sheet_is_an_html_page_with_every_code_and_a_png_of_each()
    {
        var folder = Directory.CreateTempSubdirectory("tugra-sheet-").FullName;
        try
        {
            var target = Path.Combine(folder, "sheet");

            Sheet.Write(target);

            var items = Sheet.Items();
            Assert.Equal(
                items.Select(item => item.Name + ".png").Append("sample-sheet.html").Order(StringComparer.Ordinal),
                Directory.EnumerateFiles(target).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
            var html = File.ReadAllText(Path.Combine(target, "sample-sheet.html"));
            Assert.StartsWith("<!doctype html>\n<meta charset=\"utf-8\">\n", html);
            foreach (var item in items)
            {
                Assert.Equal(item.Png(), File.ReadAllBytes(Path.Combine(target, item.Name + ".png")));
                // The expected text is right under its code, with the tab made visible.
                var expected = WebUtility.HtmlEncode(item.Text.Replace("\t", "\\t", StringComparison.Ordinal));
                Assert.Contains($"{item.Svg()}<figcaption><code dir=\"auto\">{expected}</code></figcaption>", html);
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
