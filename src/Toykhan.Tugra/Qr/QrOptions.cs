namespace Toykhan.Tugra;

/// <summary>How a text or a run of bytes is made into a QR code. The values are checked by <see cref="QrCode"/> when it encodes.</summary>
public sealed record QrOptions
{
    /// <summary>
    /// The error correction level of the code, <see cref="QrErrorCorrection.Medium"/> unless set. It is used as given: it is not raised when
    /// the data would still fit the same version.
    /// </summary>
    public QrErrorCorrection ErrorCorrection { get; init; } = QrErrorCorrection.Medium;

    /// <summary>The smallest version that may be chosen, 1 to 40 and not above <see cref="MaxVersion"/>; 1 unless set.</summary>
    public int MinVersion { get; init; } = 1;

    /// <summary>The largest version that may be chosen, 1 to 40; 40 unless set. Data that does not fit it is refused.</summary>
    public int MaxVersion { get; init; } = 40;

    /// <summary>
    /// The mask, 0 to 7, or null, which is the default, for the one with the lowest penalty. A fixed mask is meant for comparisons: the code
    /// may be harder to read than with the chosen one.
    /// </summary>
    public int? Mask { get; init; }
}
