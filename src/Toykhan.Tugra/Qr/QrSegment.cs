namespace Toykhan.Tugra;

/// <summary>A run of the bytes of the data that is written in one mode.</summary>
/// <param name="Mode">The mode.</param>
/// <param name="Start">The index of the first byte in the data.</param>
/// <param name="Length">The number of bytes, which is also the number of characters that the segment declares.</param>
internal readonly record struct QrSegment(QrMode Mode, int Start, int Length);
