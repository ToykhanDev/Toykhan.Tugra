namespace Toykhan.Tugra;

/// <summary>A color of a code that is written out, as red, green, blue and alpha.</summary>
/// <param name="R">The red part.</param>
/// <param name="G">The green part.</param>
/// <param name="B">The blue part.</param>
/// <param name="A">The alpha part: 0 is transparent, 255 is opaque.</param>
public readonly record struct CodeColor(byte R, byte G, byte B, byte A = 255);
