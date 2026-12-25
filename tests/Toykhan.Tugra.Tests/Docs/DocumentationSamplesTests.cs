using System.Text.RegularExpressions;
using ZXing;

namespace Toykhan.Tugra.Tests.Docs;

/// <summary>
/// Locks the code of README.md and of the readme of the package to code that compiles and runs. Each block of C# in one of these two files is
/// announced by a line <c>&lt;!-- sample: NAME --&gt;</c> just before its fence, and is, byte for byte, the region <c>// &lt;sample NAME&gt;</c>
/// ... <c>// &lt;/sample&gt;</c> of a method of this file, without the indentation of the region. The methods run, and what each writes is
/// checked: every PNG is read with the PNG reader of the tests and then with a reader that has nothing to do with this library.
/// </summary>
public sealed partial class DocumentationSamplesTests
{
    private const string PackageReadme = "src/Toykhan.Tugra/PACKAGE-README.md";

    private static readonly string[] Documents = ["README.md", PackageReadme];

    // A fence that names C#, at any indentation, with backticks or tildes.
    private static readonly Regex CSharpFence = new(
        "^[ \\t>]*(?:(?:[-+*]|[0-9]+[.)])[ \\t]+)?(?:`{3,}|~{3,})[ \\t]*(?:csharp|c#|cs|csx)(?![A-Za-z0-9#])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, Action<string>> Samples = new(StringComparer.Ordinal)
    {
        ["readme-qr"] = ReadmeQr,
        ["readme-qr-options"] = ReadmeQrOptions,
        ["readme-code128"] = ReadmeCode128,
        ["readme-ean13"] = ReadmeEan13,
        ["readme-drawing"] = ReadmeDrawing,
        ["readme-errors"] = ReadmeErrors,
        ["package-readme"] = PackageReadmeSample,
    };

    [Fact]
    public void Code_blocks_in_the_docs_compile_and_run()
    {
        var regions = RegionsOf(Source());
        var shown = new List<string>();
        var problems = new List<string>();
        foreach (var document in Documents)
        {
            var found = CheckPage(document, File.ReadAllText(PathOf(document)), regions);
            shown.AddRange(found.Shown);
            problems.AddRange(found.Problems);
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        // A region that no document shows, or a sample without a region, is a sample that is not in the documents any more.
        var names = Samples.Keys.Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(names, regions.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(names, shown.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

        foreach (var sample in Samples.Values)
        {
            InFolder(sample, _ => { });
        }
    }

    [Theory]
    [InlineData("```csharp\nvar a = 1;\n```\n", "needs the line")]
    [InlineData("<!-- sample: second -->\n\n~~~C#\nvar b = 2;\n~~~\n", "needs the line")]
    [InlineData("  ```cs\n  var a = 1;\n  ```\n", "needs the line")]
    [InlineData("- ```csharp\n  var a = 1;\n  ```\n", "needs the line")]
    [InlineData("<!-- sample: nobody -->\n```csharp\nvar b = 2;\n```\n", "no region")]
    [InlineData("<!-- sample: second -->\n```csharp\nvar b = 3;\n```\n", "differs from the region")]
    [InlineData("<!-- sample: second -->\n```csharp\nvar b = 2; \n```\n", "differs from the region")]
    [InlineData("<!-- sample: second -->\r\n```csharp\r\nvar b = 2;\r\n```\r\n", "carriage return")]
    [InlineData("<!-- sample: second -->\n```csharp\nvar b = 2;\n", "not closed")]
    public void A_block_that_is_not_locked_to_its_region_is_found(string page, string problem)
    {
        var regions = new Dictionary<string, string>(StringComparer.Ordinal) { ["second"] = "var b = 2;" };

        var found = CheckPage("page.md", "A page.\n\n" + page, regions);

        Assert.Contains(problem, Assert.Single(found.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public void A_locked_block_and_a_block_of_another_language_are_accepted()
    {
        var regions = new Dictionary<string, string>(StringComparer.Ordinal) { ["second"] = "var b = 2;\n\nb++;" };

        var found = CheckPage("page.md", "```bash\ndotnet build\n```\n\n<!-- sample: second -->\n```csharp\nvar b = 2;\n\nb++;\n```\n", regions);

        Assert.Empty(found.Problems);
        Assert.Equal(["second"], found.Shown);
    }

    [Fact]
    public void The_readme_sample_of_a_QR_code_writes_the_code() => InFolder(ReadmeQr, folder =>
    {
        ReadsBack(folder, "order.png", BarcodeFormat.QR_CODE, "https://example.com/orders/1042");
        Assert.StartsWith("<svg ", File.ReadAllText(Path.Combine(folder, "order.svg")), StringComparison.Ordinal);
    });

    [Fact]
    public void The_readme_sample_of_the_options_writes_the_size_and_the_color_that_it_says() => InFolder(ReadmeQrOptions, folder =>
    {
        const string text = "Harbour Street Bookshop, shelf B-12";
        var code = QrCode.Encode(text, new QrOptions { ErrorCorrection = QrErrorCorrection.High });
        var (width, _, palette, _) = ReadsBack(folder, "shelf.png", BarcodeFormat.QR_CODE, text);

        Assert.Equal((code.Size + 8) * 8, width);
        Assert.Contains(new CodeColor(0, 40, 90), palette);
        var svg = File.ReadAllText(Path.Combine(folder, "shelf.svg"));
        var side = ((code.Size + 8) * 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains($"width=\"{side}mm\"", svg, StringComparison.Ordinal);
    });

    [Fact]
    public void The_readme_sample_of_Code_128_writes_the_barcode() => InFolder(ReadmeCode128, folder =>
    {
        var (width, _, _, _) = ReadsBack(folder, "order-code128.png", BarcodeFormat.CODE_128, "ORDER-1042 B-12");

        Assert.Equal((Code128.Encode("ORDER-1042 B-12").ModuleCount + 20) * 3, width);
        Assert.StartsWith("<svg ", File.ReadAllText(Path.Combine(folder, "order-code128.svg")), StringComparison.Ordinal);
    });

    [Fact]
    public void The_readme_sample_of_EAN_13_adds_the_check_digit() => InFolder(ReadmeEan13, folder =>
    {
        var number = File.ReadAllText(Path.Combine(folder, "number.txt"));

        Assert.Equal(13, number.Length);
        Assert.StartsWith("200000001042", number, StringComparison.Ordinal);
        ReadsBack(folder, "book.png", BarcodeFormat.EAN_13, number);
    });

    [Fact]
    public void The_readme_sample_of_drawing_reads_the_model() => InFolder(ReadmeDrawing, folder =>
    {
        var code = QrCode.Encode("Order 1042");
        var rows = File.ReadAllLines(Path.Combine(folder, "modules.txt"));
        Assert.Equal(code.Size, rows.Length);
        Assert.All(rows, row => Assert.Equal(code.Size, row.Length));
        Assert.Equal("#######.", rows[0][..8]);

        // The bars of an EAN-13 barcode are 30, the first at the left edge, and the digits are 13, the first left of the bars.
        var bars = File.ReadAllLines(Path.Combine(folder, "bars.txt"));
        Assert.Equal(30, bars.Length);
        Assert.Equal("0 1", bars[0]);
        Assert.Equal("94 1", bars[^1]);
        var digits = File.ReadAllLines(Path.Combine(folder, "digits.txt"));
        Assert.Equal(13, digits.Length);
        Assert.Equal("2 -9", digits[0]);
    });

    [Fact]
    public void The_readme_sample_of_errors_gets_the_limit_in_the_message() => InFolder(ReadmeErrors, folder =>
        Assert.Contains("5000", File.ReadAllText(Path.Combine(folder, "error.txt")), StringComparison.Ordinal));

    [Fact]
    public void The_sample_of_the_package_readme_writes_the_code() => InFolder(PackageReadmeSample, folder =>
        ReadsBack(folder, "order.png", BarcodeFormat.QR_CODE, "Harbour Street Bookshop, order 1024"));

    [Theory]
    [InlineData("## What it does")]
    [InlineData("## Install")]
    [InlineData("## QR codes as SVG and PNG")]
    [InlineData("## Code 128")]
    [InlineData("## EAN-13")]
    [InlineData("## Drawing the codes yourself")]
    [InlineData("## Colors and limits")]
    [InlineData("## Errors")]
    [InlineData("## Same input, same bytes")]
    [InlineData("## Not in scope")]
    public void The_readme_has_its_sections(string heading) =>
        Assert.Contains("\n" + heading + "\n", File.ReadAllText(PathOf("README.md")), StringComparison.Ordinal);

    // What a user has to know before a code is printed. The behavior itself is locked by the tests of the library.
    [Theory]
    [InlineData("A pale foreground is accepted without an error")]
    [InlineData("a dark foreground on a light background")]
    [InlineData("7,089 digits")]
    [InlineData("4,296 characters of the alphanumeric mode")]
    [InlineData("2,953 other bytes")]
    [InlineData("65,535 characters")]
    [InlineData("16384 pixels")]
    [InlineData("no ECI")]
    [InlineData("UTF-8")]
    [InlineData("The bars of a Code 128 barcode are 15 percent of the whole width, at least 50 modules")]
    [InlineData("The bars of an EAN-13 barcode are 69 modules high")]
    public void The_readme_names_the_limits(string words) =>
        Assert.Contains(words, Regex.Replace(File.ReadAllText(PathOf("README.md")), "\\s+", " "), StringComparison.Ordinal);

    // What a contributor has to know that no script says before it is run.
    [Theory]
    [InlineData("`TUGRA_UPDATE_GOLDEN=1`")]
    [InlineData("never on CI")]
    [InlineData("dotnet run --project samples/SampleSheet -- <folder>")]
    [InlineData("needs the list of forbidden patterns")]
    public void The_contributing_guide_says_how(string words) =>
        Assert.Contains(words, Regex.Replace(File.ReadAllText(PathOf("CONTRIBUTING.md")), "\\s+", " "), StringComparison.Ordinal);

    // nuget.org shows the readme of a package on its own, away from the files of the repository.
    [Fact]
    public void The_links_of_the_package_readme_are_absolute()
    {
        var links = Regex.Matches(File.ReadAllText(PathOf(PackageReadme)), "\\]\\(([^)]+)\\)").Select(match => match.Groups[1].Value).ToList();

        Assert.NotEmpty(links);
        Assert.All(links, link => Assert.StartsWith("https://github.com/ToykhanDev/Toykhan.Tugra", link, StringComparison.Ordinal));
    }

    private static void ReadmeQr(string folder)
    {
        // <sample readme-qr>
        var code = QrCode.Encode("https://example.com/orders/1042");

        File.WriteAllText(Path.Combine(folder, "order.svg"), code.ToSvg());
        File.WriteAllBytes(Path.Combine(folder, "order.png"), code.ToPng());
        // </sample>
    }

    private static void ReadmeQrOptions(string folder)
    {
        // <sample readme-qr-options>
        var options = new QrOptions { ErrorCorrection = QrErrorCorrection.High };
        var code = QrCode.Encode("Harbour Street Bookshop, shelf B-12", options);

        // For print: a module of 0.5 mm.
        var print = new SvgOptions { ModuleSize = 0.5, Unit = SvgUnit.Millimetre };
        File.WriteAllText(Path.Combine(folder, "shelf.svg"), code.ToSvg(print));

        // For a screen: 8 pixels a module, in dark blue.
        var screen = new PngOptions { ModulePixels = 8, Foreground = new CodeColor(0, 40, 90) };
        using var stream = File.Create(Path.Combine(folder, "shelf.png"));
        code.WritePng(stream, screen);
        // </sample>
    }

    private static void ReadmeCode128(string folder)
    {
        // <sample readme-code128>
        var barcode = Code128.Encode("ORDER-1042 B-12");

        var png = barcode.ToPng(new PngOptions { ModulePixels = 3 });
        File.WriteAllBytes(Path.Combine(folder, "order-code128.png"), png);

        var svg = barcode.ToSvg(new SvgOptions { ModuleSize = 0.33, BarHeight = 60 });
        File.WriteAllText(Path.Combine(folder, "order-code128.svg"), svg);
        // </sample>
    }

    private static void ReadmeEan13(string folder)
    {
        // <sample readme-ean13>
        // Twelve digits: the thirteenth, the check digit, is added. With thirteen digits it is verified.
        var barcode = Ean13.Encode("200000001042");

        File.WriteAllBytes(Path.Combine(folder, "book.png"), barcode.ToPng());
        File.WriteAllText(Path.Combine(folder, "number.txt"), barcode.Text);
        // </sample>
    }

    private static void ReadmeDrawing(string folder)
    {
        // <sample readme-drawing>
        // A QR code is a square of modules; the quiet zone around it is yours to leave.
        var code = QrCode.Encode("Order 1042");
        var rows = Enumerable.Range(0, code.Size)
            .Select(y => string.Concat(Enumerable.Range(0, code.Size).Select(x => code.IsDark(x, y) ? '#' : '.')));
        File.WriteAllLines(Path.Combine(folder, "modules.txt"), rows);

        // A barcode is a run of widths, in modules: bar, space, bar and so on.
        var barcode = Ean13.Encode("200000001042");
        var bars = new List<string>();
        var position = 0;
        for (var i = 0; i < barcode.Widths.Count; i++)
        {
            if (i % 2 == 0)
            {
                bars.Add($"{position} {barcode.Widths[i]}");
            }

            position += barcode.Widths[i];
        }

        File.WriteAllLines(Path.Combine(folder, "bars.txt"), bars);

        // EAN-13 also says where each digit goes: the left edge of a cell of 7 modules under the bars.
        File.WriteAllLines(Path.Combine(folder, "digits.txt"), barcode.Digits.Select(d => $"{d.Digit} {d.Module}"));
        // </sample>
    }

    private static void ReadmeErrors(string folder)
    {
        // <sample readme-errors>
        try
        {
            QrCode.Encode(new string('A', 5000));
        }
        catch (ArgumentException error)
        {
            // Nothing is cut short: the message says why, and what the limit is.
            File.WriteAllText(Path.Combine(folder, "error.txt"), error.Message);
        }

        // </sample>
    }

    private static void PackageReadmeSample(string folder)
    {
        // <sample package-readme>
        var code = QrCode.Encode("Harbour Street Bookshop, order 1024");

        File.WriteAllBytes(Path.Combine(folder, "order.png"), code.ToPng());
        // </sample>
    }

    private static (int Width, int Height, CodeColor[] Palette, byte[] Luminance) ReadsBack(
        string folder, string name, BarcodeFormat format, string text)
    {
        var png = File.ReadAllBytes(Path.Combine(folder, name));
        Assert.Equal(text, IndependentReader.Read(png, format));

        return TestPng.Read(png);
    }

    private static void InFolder(Action<string> sample, Action<string> check)
    {
        var folder = Directory.CreateTempSubdirectory("tugra-docs-").FullName;
        try
        {
            sample(folder);
            check(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string PathOf(string document)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Toykhan.Tugra.slnx")))
            {
                return Path.Combine(folder.FullName, document);
            }
        }

        throw new InvalidOperationException("The root of the repository is not above the folder of the tests.");
    }

    private static string Source() =>
        File.ReadAllText(PathOf("tests/Toykhan.Tugra.Tests/Docs/DocumentationSamplesTests.cs"));

    // The regions of this file by name, each without the indentation of its opening line and without blank lines at its ends.
    private static Dictionary<string, string> RegionsOf(string source)
    {
        var regions = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in Region().Matches(source.ReplaceLineEndings("\n")))
        {
            var indent = match.Groups["indent"].Value;
            var lines = match.Groups["body"].Value.Split('\n')
                .Select(line => line.StartsWith(indent, StringComparison.Ordinal) ? line[indent.Length..] : line);
            regions.Add(match.Groups["name"].Value, string.Join('\n', lines).Trim('\n'));
        }

        return regions;
    }

    // The problems of the blocks of C# of a page, and the samples that the page shows as they are.
    private static (List<string> Shown, List<string> Problems) CheckPage(
        string name, string page, Dictionary<string, string> regions)
    {
        var shown = new List<string>();
        var problems = new List<string>();
        var lines = page.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (!CSharpFence.IsMatch(lines[i]))
            {
                continue;
            }

            var where = $"{name}:{i + 1}: ";
            var marker = i > 0 ? Marker().Match(lines[i - 1].TrimEnd('\r')) : Match.Empty;
            var fence = lines[i].TrimEnd('\r');
            var end = Array.FindIndex(lines, i + 1, line => line.Trim() is "```" or "~~~");
            if (lines[i].EndsWith('\r'))
            {
                problems.Add(where + "the block has a carriage return; the files are kept with LF.");
            }
            else if (!marker.Success || !(fence.StartsWith("```", StringComparison.Ordinal) || fence.StartsWith("~~~", StringComparison.Ordinal)))
            {
                problems.Add(where + "a block of C# needs the line '<!-- sample: NAME -->' just before it, at the top level of the page.");
            }
            else if (end < 0)
            {
                problems.Add(where + "the block is not closed.");
            }
            else if (!regions.TryGetValue(marker.Groups["name"].Value, out var region))
            {
                problems.Add(where + $"there is no region '// <sample {marker.Groups["name"].Value}>' in the tests.");
            }
            else if (!string.Equals(string.Join('\n', lines[(i + 1)..end]), region, StringComparison.Ordinal))
            {
                problems.Add(where + $"the block differs from the region '{marker.Groups["name"].Value}' of the tests.");
            }
            else
            {
                shown.Add(marker.Groups["name"].Value);
            }

            i = end < 0 ? lines.Length : end;
        }

        return (shown, problems);
    }

    [GeneratedRegex("^(?<indent> *)// <sample (?<name>[a-z0-9-]+)>\n(?<body>.*?)^ *// </sample>", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Region();

    [GeneratedRegex("^<!-- sample: (?<name>[a-z0-9-]+) -->$")]
    private static partial Regex Marker();
}
