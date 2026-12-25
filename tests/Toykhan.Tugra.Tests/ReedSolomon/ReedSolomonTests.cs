namespace Toykhan.Tugra.Tests;

public class ReedSolomonTests
{
    [Fact]
    public void Generator_of_degree_7_matches_the_published_polynomial()
    {
        Assert.Equal(FromExponents(0, 87, 229, 146, 149, 238, 102, 21), ReedSolomon.Generator(7));
    }

    [Fact]
    public void Generator_of_degree_10_matches_the_published_polynomial()
    {
        Assert.Equal(FromExponents(0, 251, 67, 46, 61, 118, 70, 64, 94, 32, 45), ReedSolomon.Generator(10));
    }

    [Theory]
    [InlineData(1, new byte[] { 1, 1 })]
    [InlineData(2, new byte[] { 1, 3, 2 })]
    [InlineData(3, new byte[] { 1, 7, 14, 8 })]
    public void Small_generators_match_the_worked_multiplications(int degree, byte[] expected)
    {
        Assert.Equal(expected, ReedSolomon.Generator(degree));
    }

    [Fact]
    public void The_remainder_of_HELLO_WORLD_1M_matches_the_tutorial()
    {
        byte[] data = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17];

        byte[] expected = [196, 35, 39, 119, 235, 215, 231, 226, 93, 23];

        Assert.Equal(expected, ReedSolomon.Remainder(data, 10));
    }

    [Fact]
    public void The_remainder_of_no_data_is_zeros()
    {
        Assert.Equal(new byte[10], ReedSolomon.Remainder([], 10));
    }

    [Fact]
    public void A_codeword_with_its_remainder_divides_the_generator()
    {
        foreach (var (data, eccCount) in RandomBlocks())
        {
            var ecc = ReedSolomon.Remainder(data, eccCount);

            Assert.Equal(eccCount, ecc.Length);
            Assert.Equal(new byte[eccCount], ReedSolomon.Remainder([.. data, .. ecc], eccCount));
        }
    }

    [Fact]
    public void A_codeword_with_its_remainder_is_zero_at_every_root_of_the_generator()
    {
        foreach (var (data, eccCount) in RandomBlocks())
        {
            byte[] codeword = [.. data, .. ReedSolomon.Remainder(data, eccCount)];

            for (var root = 0; root < eccCount; root++)
            {
                Assert.Equal(0, Evaluate(codeword, GaloisField.Exp(root)));
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(255)]
    public void A_degree_outside_the_field_is_rejected(int degree)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ReedSolomon.Generator(degree));

        Assert.Equal("degree", error.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(255)]
    public void A_correction_count_outside_the_field_is_rejected(int eccCount)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ReedSolomon.Remainder([1, 2, 3], eccCount));

        Assert.Equal("eccCount", error.ParamName);
    }

    [Fact]
    public void The_largest_degree_is_accepted()
    {
        Assert.Equal(255, ReedSolomon.Generator(254).Length);
        Assert.Equal(254, ReedSolomon.Remainder([1], 254).Length);
    }

    private static byte[] FromExponents(params int[] exponents) => [.. exponents.Select(GaloisField.Exp)];

    // Blocks of 1 to 100 bytes with 1 to 30 correction codewords, the most that a QR code block has. The seed is fixed.
    private static IEnumerable<(byte[] Data, int EccCount)> RandomBlocks()
    {
        var random = new Random(20261223);
        for (var run = 0; run < 300; run++)
        {
            var data = new byte[random.Next(1, 101)];
            random.NextBytes(data);
            yield return (data, random.Next(1, 31));
        }
    }

    // Horner's rule; the first byte is the coefficient of the highest power.
    private static int Evaluate(byte[] polynomial, byte x)
    {
        var value = 0;
        foreach (var coefficient in polynomial)
        {
            value = GaloisField.Multiply((byte)value, x) ^ coefficient;
        }

        return value;
    }
}
