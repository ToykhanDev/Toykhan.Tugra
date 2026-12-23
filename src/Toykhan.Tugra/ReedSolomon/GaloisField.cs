namespace Toykhan.Tugra;

/// <summary>
/// The arithmetic of GF(256) that QR codes use: a byte is a polynomial over GF(2), addition is exclusive or, and a product is reduced by
/// x^8 + x^4 + x^3 + x^2 + 1. The element 2 (alpha) has order 255, so every byte but 0 is one of its powers, and a product is found by adding
/// those powers.
/// </summary>
internal static class GaloisField
{
    private const int FieldPolynomial = 0x11D;

    // The number of nonzero elements, after which the powers of alpha repeat.
    private const int Order = 255;

    private static readonly byte[] Powers = new byte[Order];
    private static readonly byte[] Logarithms = new byte[Order + 1];

    static GaloisField()
    {
        var value = 1;
        for (var power = 0; power < Order; power++)
        {
            Powers[power] = (byte)value;
            Logarithms[value] = (byte)power;
            value <<= 1;
            if (value > 0xFF)
            {
                value ^= FieldPolynomial;
            }
        }
    }

    /// <summary>Alpha raised to a power.</summary>
    /// <param name="power">The exponent, 0 or more.</param>
    /// <returns>The element.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="power"/> is negative.</exception>
    internal static byte Exp(int power)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(power);
        return Powers[power % Order];
    }

    /// <summary>The power, 0 to 254, to which alpha is raised to give an element.</summary>
    /// <param name="value">The element, not 0.</param>
    /// <returns>The exponent.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is 0, which is not a power of alpha.</exception>
    internal static int Log(byte value)
    {
        ArgumentOutOfRangeException.ThrowIfZero(value);
        return Logarithms[value];
    }

    /// <summary>The product of two elements.</summary>
    internal static byte Multiply(byte a, byte b) => a == 0 || b == 0 ? (byte)0 : Exp(Logarithms[a] + Logarithms[b]);
}
