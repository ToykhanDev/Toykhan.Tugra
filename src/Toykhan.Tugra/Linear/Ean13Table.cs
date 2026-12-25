namespace Toykhan.Tugra;

/// <summary>
/// The patterns of the digits of EAN-13. A pattern has 7 bits, one for a module, the highest at the left; 1 is a bar and 0 a space.
/// </summary>
internal static class Ean13Table
{
    private const int Modules = 7;

    // The other two sets are made from this one.
    private static ReadOnlySpan<byte> LeftOdd =>
    [
        0b0001101, 0b0011001, 0b0010011, 0b0111101, 0b0100011, 0b0110001, 0b0101111, 0b0111011, 0b0110111, 0b0001011,
    ];

    // The sets of the six digits of the left half, by the first digit, which has no bars of its own.
    private static readonly string[] Parities =
        ["LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL"];

    /// <summary>The pattern of a digit in the set L, of the left half.</summary>
    public static int L(int digit) => LeftOdd[digit];

    /// <summary>The pattern of a digit in the set G, of the left half: that of the set R from right to left.</summary>
    public static int G(int digit)
    {
        var right = R(digit);
        var reversed = 0;
        for (var module = 0; module < Modules; module++)
        {
            reversed = (reversed << 1) | ((right >> module) & 1);
        }

        return reversed;
    }

    /// <summary>The pattern of a digit in the set R, of the right half: that of the set L with bars and spaces exchanged.</summary>
    public static int R(int digit) => ~LeftOdd[digit] & ((1 << Modules) - 1);

    /// <summary>Six letters, L or G: the sets of the digits of the left half when the first digit is this one.</summary>
    public static string Parity(int firstDigit) => Parities[firstDigit];
}
