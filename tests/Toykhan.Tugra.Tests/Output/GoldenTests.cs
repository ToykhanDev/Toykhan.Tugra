using System.Security.Cryptography;
using System.Text;

namespace Toykhan.Tugra.Tests;

public class GoldenTests
{
    [Fact]
    public void Golden_files_are_byte_for_byte_the_same()
    {
        var update = Golden.Updating(
            Environment.GetEnvironmentVariable(Golden.UpdateVariable), Environment.GetEnvironmentVariable("CI"));
        var folder = Golden.Folder();
        var outputs = Outputs().ToList();

        var failures = outputs.Select(output => Golden.Difference(folder, output.Name, output.Bytes, update)).OfType<string>().ToList();

        Assert.True(failures.Count == 0, string.Join('\n', failures));
        // And there is no golden file that nothing is compared with.
        Assert.Equal(
            outputs.Select(output => output.Name).Order(StringComparer.Ordinal),
            Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_golden_file_that_differs_or_is_missing_is_named_with_how_to_update_it()
    {
        var folder = Directory.CreateTempSubdirectory("tugra-golden-").FullName;
        try
        {
            var missing = Golden.Difference(folder, "qr/sample.txt", [1, 2], update: false);
            Assert.Equal(
                "The golden file qr/sample.txt is missing: run the tests with TUGRA_UPDATE_GOLDEN=1 to write it, and review it.", missing);
            Assert.False(File.Exists(Path.Combine(folder, "qr", "sample.txt")));

            Assert.Null(Golden.Difference(folder, "qr/sample.txt", [1, 2], update: true));
            Assert.Null(Golden.Difference(folder, "qr/sample.txt", [1, 2], update: false));

            foreach (var other in new byte[][] { [1, 3], [1], [1, 2, 3] })
            {
                Assert.Equal(
                    "The output differs from the golden file qr/sample.txt: if the change is meant, write it with TUGRA_UPDATE_GOLDEN=1 "
                    + "and review it.",
                    Golden.Difference(folder, "qr/sample.txt", other, update: false));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_golden_files_are_never_written_on_CI()
    {
        Assert.True(Golden.Updating("1", null));
        Assert.False(Golden.Updating(null, null));
        Assert.False(Golden.Updating("0", null));
        Assert.False(Golden.Updating(null, "true"));
        foreach (var ci in new[] { "true", "1", "" })
        {
            var error = Assert.Throws<InvalidOperationException>(() => Golden.Updating("1", ci));

            Assert.Contains("TUGRA_UPDATE_GOLDEN cannot be used on CI", error.Message);
        }
    }

    // A QR code keeps its modules, its SVG and the SHA-256 of its PNG; a linear barcode its SVG and the SHA-256 of its PNG.
    private static IEnumerable<(string Name, byte[] Bytes)> Outputs()
    {
        var digits = string.Concat(Enumerable.Range(0, 154).Select(i => (char)('0' + (((i * 7) + (i / 10)) % 10))));
        (string Name, QrCode Code, int Version)[] symbols =
        [
            ("hello-world-1q", QrCode.Encode("HELLO WORLD", new QrOptions { ErrorCorrection = QrErrorCorrection.Quartile }), 1),
            ("turkish-text", QrCode.Encode("Çağlayan Kitabevi"), 2),
            ("numeric-7h", QrCode.Encode(digits, new QrOptions { ErrorCorrection = QrErrorCorrection.High }), 7),
            ("bytes-40l", QrCode.Encode(BookshopText.OfLength(2_953), new QrOptions { ErrorCorrection = QrErrorCorrection.Low }), 40),
        ];
        foreach (var (name, code, version) in symbols)
        {
            Assert.Equal(version, code.Version);
            yield return ($"qr/{name}.txt", Encoding.ASCII.GetBytes(Grid(code)));
            yield return ($"qr/{name}.svg", Svg(code.WriteSvg));
            yield return ($"{name}.png.sha256", Hash(code.ToPng()));
        }

        (string Name, LinearBarcode Code)[] bars =
        [
            ("code128-order", Code128.Encode("KTB-2026-00042")),
            ("ean13-book", Ean13.Encode("978605000000")),
        ];
        foreach (var (name, code) in bars)
        {
            yield return ($"linear/{name}.svg", Svg(code.WriteSvg));
            yield return ($"{name}.png.sha256", Hash(code.ToPng()));
        }
    }

    // A line for each row of modules, without the quiet zone: # for a dark module and . for a light one.
    private static string Grid(QrCode code)
    {
        var grid = new StringBuilder();
        for (var y = 0; y < code.Size; y++)
        {
            for (var x = 0; x < code.Size; x++)
            {
                grid.Append(code.IsDark(x, y) ? '#' : '.');
            }

            grid.Append('\n');
        }

        return grid.ToString();
    }

    private static byte[] Svg(Action<Stream, SvgOptions?> write)
    {
        using var stream = new MemoryStream();
        write(stream, null);

        return stream.ToArray();
    }

    private static byte[] Hash(byte[] png) => Encoding.ASCII.GetBytes(Convert.ToHexString(SHA256.HashData(png)).ToLowerInvariant() + "\n");
}
