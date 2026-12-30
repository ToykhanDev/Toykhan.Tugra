namespace Toykhan.Tugra;

/// <summary>A color of a code that is written out, as red, green, blue and alpha.</summary>
/// <param name="R">The red part.</param>
/// <param name="G">The green part.</param>
/// <param name="B">The blue part.</param>
/// <param name="A">The alpha part: 0 is transparent, 255 is opaque.</param>
public readonly record struct CodeColor(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>Opaque black, the color of the modules unless another is set.</summary>
    public static CodeColor Black { get; } = new(0, 0, 0);

    /// <summary>Opaque white, the color of the background unless another is set.</summary>
    public static CodeColor White { get; } = new(255, 255, 255);
}
