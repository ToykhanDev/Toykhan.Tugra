using System.Text;

namespace Toykhan.Tugra.Tests;

public class DeflaterTests
{
    [Fact]
    public void Deflate_output_inflates_with_the_framework()
    {
        var random = new byte[100_000];
        new Random(1024).NextBytes(random);
        byte[][] inputs = [[], [7], new byte[258], new byte[259], random, Encoding.ASCII.GetBytes("Shelf B-12, shelf B-13")];

        foreach (var input in inputs)
        {
            Assert.Equal(input, TestPng.Inflate(Deflater.Compress(input)));
        }
    }

    // Every length code and its extra bits, for bytes of the codes of 8 and of 9 bits.
    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)200)]
    public void Every_run_length_inflates_back(byte value)
    {
        for (var length = 1; length <= 600; length++)
        {
            var input = new byte[length + 1];
            Array.Fill(input, value);
            input[length] = (byte)(value + 1);

            Assert.Equal(input, TestPng.Inflate(Deflater.Compress(input)));
        }
    }

    // A header of 78 01, one last block with the fixed codes, and the Adler-32 at the end.
    [Theory]
    [InlineData("", "7801030000000001")]
    [InlineData("a", "78014B040000620062")]
    [InlineData("aaa", "78014B4C4C040002490124")]
    [InlineData("aaaa", "78014B04020003CE0185")]
    public void The_compressed_bytes_are_those_of_the_fixed_codes(string text, string bytes)
    {
        Assert.Equal(bytes, Convert.ToHexString(Deflater.Compress(Encoding.ASCII.GetBytes(text))));
    }

    // A match copies the byte before 3 to 258 times. With 3 bits of header, 7 of the end and 13 or 18 of a match, the length tells what is in it.
    [Theory]
    [InlineData(258, 11)]
    [InlineData(259, 10)]
    [InlineData(260, 11)]
    [InlineData(517, 12)]
    public void A_run_is_a_byte_and_the_longest_matches(int length, int compressed)
    {
        Assert.Equal(compressed, Deflater.Compress(new byte[length]).Length);
    }

    [Fact]
    public void Only_repeats_of_the_byte_before_are_matches()
    {
        // Eight literals of 8 bits, although the pairs repeat.
        Assert.Equal(16, Deflater.Compress("abababab"u8).Length);
    }

    [Fact]
    public void Adler32_and_Crc32_of_known_strings()
    {
        Assert.Equal(0x11E60398u, Adler32.Compute("Wikipedia"u8));
        Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));
    }

    // The sums are taken modulo 65521 and must not overflow on the way: the largest bytes make them grow fastest.
    [Theory]
    [InlineData(5552)]
    [InlineData(5553)]
    [InlineData(100_000)]
    public void Adler32_of_many_of_the_largest_byte(int length)
    {
        var input = new byte[length];
        Array.Fill(input, byte.MaxValue);
        var a = (1 + (255L * length)) % 65521;
        var b = (length + (255L * length * (length + 1L) / 2)) % 65521;

        Assert.Equal((uint)((b << 16) | a), Adler32.Compute(input));
    }
}
