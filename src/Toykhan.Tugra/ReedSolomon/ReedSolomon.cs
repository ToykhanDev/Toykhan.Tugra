namespace Toykhan.Tugra;

/// <summary>
/// The Reed-Solomon encoder of QR codes. A polynomial is an array of its coefficients in GF(256), the highest power first. The generator of
/// degree n has the roots alpha^0 to alpha^(n-1), and the correction codewords are the remainder of the data, shifted up by n powers, divided
/// by it, so that the data followed by them is a multiple of the generator.
/// </summary>
internal static class ReedSolomon
{
    // A block of GF(256) has at most 255 codewords, and at least one of them is data.
    private const int MaxDegree = 254;

    /// <summary>The generator polynomial of a number of correction codewords.</summary>
    /// <param name="degree">The number of correction codewords, 1 to 254.</param>
    /// <returns>The degree + 1 coefficients, the highest power first, which is 1.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="degree"/> is not between 1 and 254.</exception>
    internal static byte[] Generator(int degree)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(degree, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(degree, MaxDegree);

        var generator = new byte[degree + 1];
        generator[0] = 1;

        // Multiplies by (x - alpha^root) once for each root; in this field minus is plus. From the low end up, every step reads the
        // coefficient of the previous product before it is overwritten.
        for (var root = 0; root < degree; root++)
        {
            var factor = GaloisField.Exp(root);
            for (var i = root + 1; i > 0; i--)
            {
                generator[i] ^= GaloisField.Multiply(generator[i - 1], factor);
            }
        }

        return generator;
    }

    /// <summary>The correction codewords of a block of data.</summary>
    /// <param name="data">The data codewords, the first one the highest power.</param>
    /// <param name="eccCount">The number of correction codewords, 1 to 254.</param>
    /// <returns>The <paramref name="eccCount"/> codewords, in the order in which they follow the data.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="eccCount"/> is not between 1 and 254.</exception>
    internal static byte[] Remainder(ReadOnlySpan<byte> data, int eccCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(eccCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(eccCount, MaxDegree);

        var generator = Generator(eccCount);
        var remainder = new byte[eccCount];

        // Long division, one term of the data at a time; the leading 1 of the generator cancels the term, so it is not stored.
        foreach (var codeword in data)
        {
            var factor = (byte)(codeword ^ remainder[0]);
            remainder.AsSpan(1).CopyTo(remainder);
            remainder[^1] = 0;
            for (var i = 0; i < eccCount; i++)
            {
                remainder[i] ^= GaloisField.Multiply(generator[i + 1], factor);
            }
        }

        return remainder;
    }
}
