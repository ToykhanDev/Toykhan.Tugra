using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>
/// An EAN-13 barcode (ISO/IEC 15420), with its 13 digits and their places. All its bars are alike: guard bars are not longer and no
/// digits are drawn.
/// </summary>
public sealed class Ean13 : LinearBarcode
{
    private const int QuietZoneAtLeft = 11;
    private const int QuietZoneAtRight = 7;
    private const int Length = 13;
    private const int Half = 6;
    private const int DigitModules = 7;

    // The first modules of the two halves and the place of the first digit, counted from the first bar.
    private const int FirstDigitModule = -9;
    private const int LeftModule = 3;
    private const int RightModule = 50;

    private Ean13(string digits, IReadOnlyList<int> widths, IReadOnlyList<Ean13Digit> places)
        : base(digits, widths, QuietZoneAtLeft, QuietZoneAtRight) => Digits = places;

    /// <summary>The 13 digits from left to right, each with the place where it is written for a person to read.</summary>
    public IReadOnlyList<Ean13Digit> Digits { get; }

    /// <summary>Makes the EAN-13 barcode of a number. The check digit is added to 12 digits and verified in 13.</summary>
    /// <param name="digits">12 or 13 ASCII digits, 0 to 9, without spaces or hyphens.</param>
    /// <returns>The barcode; its <see cref="LinearBarcode.Text"/> has the 13 digits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="digits"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// There is a character that is not a digit (the message gives its index), there are not 12 or 13 digits, or the thirteenth is not the
    /// check digit of the others (the message gives the right one).
    /// </exception>
    public static Ean13 Encode(string digits)
    {
        ArgumentNullException.ThrowIfNull(digits);
        Check(digits);

        var check = CheckDigit(digits);
        if (digits.Length == Length && digits[Length - 1] != check)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture, $"The check digit {digits[Length - 1]} is wrong; it should be {check}.");
            throw new ArgumentException(message, nameof(digits));
        }

        var number = digits.Length == Length ? digits : digits + check;

        return new Ean13(number, Bars(number), Places(number));
    }

    private static void Check(string digits)
    {
        for (var index = 0; index < digits.Length; index++)
        {
            if (!char.IsAsciiDigit(digits[index]))
            {
                // The code point of a surrogate pair, and the single code unit where a pair is broken.
                var codePoint = char.IsSurrogatePair(digits, index) ? char.ConvertToUtf32(digits, index) : digits[index];
                var message = string.Create(
                    CultureInfo.InvariantCulture, $"The character U+{codePoint:X4} at index {index} is not a digit from 0 to 9.");
                throw new ArgumentException(message, nameof(digits));
            }
        }

        if (digits.Length is not (Length - 1 or Length))
        {
            var message = string.Create(
                CultureInfo.InvariantCulture, $"An EAN-13 symbol needs 12 or 13 digits, but {digits.Length} were given.");
            throw new ArgumentException(message, nameof(digits));
        }
    }

    // The first twelve digits weigh 1 and 3 in turn; the check digit brings the sum to a multiple of ten.
    private static char CheckDigit(string digits)
    {
        var sum = 0;
        for (var i = 0; i < Length - 1; i++)
        {
            sum += (digits[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }

    // Guard, six digits, centre guard, six digits, guard: 95 modules, given here as bits and then measured as runs.
    private static List<int> Bars(string number)
    {
        var modules = new List<bool>(95);
        var parity = Ean13Table.Parity(number[0] - '0');

        Append(0b101, 3);
        for (var k = 0; k < Half; k++)
        {
            var digit = number[1 + k] - '0';
            Append(parity[k] == 'L' ? Ean13Table.L(digit) : Ean13Table.G(digit), DigitModules);
        }

        Append(0b01010, 5);
        for (var k = 0; k < Half; k++)
        {
            Append(Ean13Table.R(number[1 + Half + k] - '0'), DigitModules);
        }

        Append(0b101, 3);

        var widths = new List<int>(59);
        var start = 0;
        for (var i = 1; i <= modules.Count; i++)
        {
            if (i == modules.Count || modules[i] != modules[start])
            {
                widths.Add(i - start);
                start = i;
            }
        }

        return widths;

        void Append(int pattern, int count)
        {
            for (var bit = count - 1; bit >= 0; bit--)
            {
                modules.Add(((pattern >> bit) & 1) != 0);
            }
        }
    }

    private static IReadOnlyList<Ean13Digit> Places(string number)
    {
        var places = new Ean13Digit[Length];
        places[0] = new Ean13Digit(number[0], FirstDigitModule);
        for (var k = 0; k < Half; k++)
        {
            places[1 + k] = new Ean13Digit(number[1 + k], LeftModule + (DigitModules * k));
            places[1 + Half + k] = new Ean13Digit(number[1 + Half + k], RightModule + (DigitModules * k));
        }

        return Array.AsReadOnly(places);
    }
}
