namespace Toykhan.Tugra.Tests;

public class QrCodewordsTests
{
    // Thonky, "Structure Final Message": the data codewords of the 5-Q example, one block a row, two blocks of 15 and two of 16.
    private static readonly byte[] TutorialData =
    [
        67, 85, 70, 134, 87, 38, 85, 194, 119, 50, 6, 18, 6, 103, 38,
        246, 246, 66, 7, 118, 134, 242, 7, 38, 86, 22, 198, 199, 146, 6,
        182, 230, 247, 119, 50, 7, 118, 134, 87, 38, 82, 6, 134, 151, 50, 7,
        70, 247, 118, 86, 194, 6, 151, 50, 224, 236, 17, 236, 17, 236, 17, 236,
    ];

    // The same page: the data codewords after interleaving.
    private static readonly byte[] InterleavedData =
    [
        67, 246, 182, 70, 85, 246, 230, 247, 70, 66, 247, 118, 134, 7, 119, 86,
        87, 118, 50, 194, 38, 134, 7, 6, 85, 242, 118, 151, 194, 7, 134, 50,
        119, 38, 87, 224, 50, 86, 38, 236, 6, 22, 82, 17, 18, 198, 6, 236,
        6, 199, 134, 17, 103, 146, 151, 236, 38, 6, 50, 17, 7, 236,
    ];

    // The same page: the 18 correction codewords of each of the four blocks after interleaving.
    private static readonly byte[] InterleavedCorrection =
    [
        213, 87, 148, 140, 199, 204, 116, 100, 11, 96, 177, 250, 45, 60, 212, 247, 115, 202,
        76, 108, 247, 182, 133, 131, 241, 124, 75, 37, 223, 157, 242, 104, 229, 200, 238, 253,
        248, 134, 76, 113, 154, 27, 195, 111, 117, 129, 230, 235, 154, 209, 189, 197, 111, 17,
        10, 83, 86, 163, 108, 6, 161, 163, 240, 205, 111, 120, 192, 89, 39, 133, 141, 74,
    ];

    [Fact]
    public void Interleaving_of_5Q_matches_the_tutorial()
    {
        var codewords = QrCodewords.Interleave(TutorialData, 5, QrErrorCorrection.Quartile);

        Assert.Equal(134, codewords.Length);
        Assert.Equal(InterleavedData[..8], codewords[..8]);
        Assert.Equal(InterleavedCorrection[^8..], codewords[^8..]);
        Assert.Equal<byte>([.. InterleavedData, .. InterleavedCorrection], codewords);
    }

    [Fact]
    public void A_single_block_is_the_data_followed_by_its_correction_codewords()
    {
        byte[] data = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17];

        var codewords = QrCodewords.Interleave(data, 1, QrErrorCorrection.Medium);

        Assert.Equal<byte>([.. data, .. ReedSolomon.Remainder(data, 10)], codewords);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    [InlineData(63)]
    public void Data_of_another_length_is_refused(int length)
    {
        var exception = Assert.Throws<ArgumentException>(() => QrCodewords.Interleave(new byte[length], 5, QrErrorCorrection.Quartile));

        Assert.Equal("dataCodewords", exception.ParamName);
    }
}
