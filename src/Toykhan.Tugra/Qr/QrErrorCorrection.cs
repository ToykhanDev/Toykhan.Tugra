namespace Toykhan.Tugra;

/// <summary>
/// How much of a QR code can be restored when it is damaged or partly covered. A higher level takes more of the symbol for its correction
/// codewords, so that the same data may need a larger version.
/// </summary>
public enum QrErrorCorrection
{
    /// <summary>About 7 percent of the codewords can be restored.</summary>
    Low,

    /// <summary>About 15 percent of the codewords can be restored.</summary>
    Medium,

    /// <summary>About 25 percent of the codewords can be restored.</summary>
    Quartile,

    /// <summary>About 30 percent of the codewords can be restored.</summary>
    High,
}
