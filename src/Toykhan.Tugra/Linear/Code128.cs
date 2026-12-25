using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>A Code 128 barcode of ASCII text (ISO/IEC 15417). The same text gives the same barcode on every system.</summary>
public sealed class Code128 : LinearBarcode
{
    private const int QuietZone = 10;
    private const int LongestText = 65_535;
    private const int Stop = 106;
    private const int CheckModulus = 103;

    private Code128(string text, IReadOnlyList<int> widths, IReadOnlyList<int> symbols)
        : base(text, widths, QuietZone, QuietZone) => Symbols = symbols;

    /// <summary>The values of the symbols: the start, the data with its changes of code set, the check symbol and the stop.</summary>
    internal IReadOnlyList<int> Symbols { get; }

    /// <summary>
    /// Makes the Code 128 barcode of a text. The code sets A, B and C are chosen and changed so that the barcode has as few symbols as
    /// possible, and the check symbol is added.
    /// </summary>
    /// <param name="text">The text: ASCII characters, 0 to 127, at least one and at most 65,535.</param>
    /// <returns>The barcode.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The text is empty, has more than 65,535 characters, or has a character above 127; the message gives its index.
    /// </exception>
    public static Code128 Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Check(text);

        var symbols = Code128Planner.Plan(text);
        symbols.Add(CheckSymbol(symbols));
        symbols.Add(Stop);

        var widths = new List<int>((6 * symbols.Count) + 1);
        foreach (var symbol in symbols)
        {
            foreach (var width in Code128Table.Widths(symbol))
            {
                widths.Add(width);
            }
        }

        return new Code128(text, widths, symbols.AsReadOnly());
    }

    private static void Check(string text)
    {
        if (text.Length == 0)
        {
            throw new ArgumentException("The text is empty; a Code 128 symbol needs at least one character.", nameof(text));
        }

        if (text.Length > LongestText)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture, $"The text has {text.Length} characters; a Code 128 symbol takes at most {LongestText} here.");
            throw new ArgumentException(message, nameof(text));
        }

        for (var index = 0; index < text.Length; index++)
        {
            if (!char.IsAscii(text[index]))
            {
                // The code point of a surrogate pair, and the single code unit where a pair is broken.
                var codePoint = char.IsSurrogatePair(text, index) ? char.ConvertToUtf32(text, index) : text[index];
                var message = string.Create(
                    CultureInfo.InvariantCulture, $"The character U+{codePoint:X4} at index {index} cannot be put in a Code 128 symbol.");
                throw new ArgumentException(message, nameof(text));
            }
        }
    }

    // The start counts once and each symbol after it as many times as its position, modulo 103; reduced at every step, as a long text would
    // overflow the sum.
    private static int CheckSymbol(List<int> symbols)
    {
        var sum = symbols[0];
        for (var position = 1; position < symbols.Count; position++)
        {
            sum = (sum + (position % CheckModulus * symbols[position])) % CheckModulus;
        }

        return sum;
    }
}
