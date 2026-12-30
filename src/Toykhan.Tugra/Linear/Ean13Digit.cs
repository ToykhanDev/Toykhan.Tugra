namespace Toykhan.Tugra;

/// <summary>A digit of an EAN-13 barcode and the place where it is written under the bars for a person to read.</summary>
/// <param name="Digit">The digit, 0 to 9.</param>
/// <param name="Module">
/// The left edge of the cell of the digit, 7 modules wide, in modules from the left edge of the first bar. It is -9 for the first digit,
/// which stands in the left quiet zone.
/// </param>
public readonly record struct Ean13Digit(char Digit, int Module);
