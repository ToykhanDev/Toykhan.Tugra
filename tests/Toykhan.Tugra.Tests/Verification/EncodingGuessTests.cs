using ZXing;

namespace Toykhan.Tugra.Tests;

public class EncodingGuessTests
{
    // The library writes UTF-8 and no ECI header that would say so: a reader that is not told the encoding has to find it from the bytes.
    [Fact]
    public void Readers_that_guess_the_encoding_get_UTF8()
    {
        var failures = new List<string>();
        foreach (var text in BookshopText.Unicode)
        {
            foreach (var level in Enum.GetValues<QrErrorCorrection>())
            {
                var png = QrCode.Encode(text, new QrOptions { ErrorCorrection = level }).ToPng();

                if (IndependentReader.Difference(png, BarcodeFormat.QR_CODE, text, level.ToString(), characterSet: null) is string failure)
                {
                    failures.Add(failure);
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }
}
