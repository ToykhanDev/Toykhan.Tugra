namespace Toykhan.Tugra;

/// <summary>Builds the symbol of segments of data: the codewords, the patterns, the mask and the description of both.</summary>
internal static class QrEncoder
{
    private const int Masks = 8;

    /// <summary>The code of the segments, in a symbol of the version and level.</summary>
    /// <param name="data">The bytes that the segments are runs of.</param>
    /// <param name="segments">The segments, each of which holds only what its mode can.</param>
    /// <param name="level">The error correction level of the symbol.</param>
    /// <param name="version">The version of the symbol.</param>
    /// <param name="mask">The mask, 0 to 7, or null for the one with the lowest penalty, of equal ones the lowest mask.</param>
    /// <exception cref="ArgumentException">The segments do not fit the symbol.</exception>
    internal static QrCode Encode(ReadOnlySpan<byte> data, IReadOnlyList<QrSegment> segments, QrErrorCorrection level, int version, int? mask)
    {
        var codewords = QrCodewords.Interleave(QrDataEncoder.DataCodewords(data, segments, version, level), version, level);
        var unmasked = new QrMatrix(version);
        unmasked.Place(codewords);
        unmasked.DrawVersion();

        if (mask is int fixedMask)
        {
            return new QrCode(Masked(unmasked, level, fixedMask), level, fixedMask);
        }

        var best = Masked(unmasked, level, 0);
        var bestMask = 0;
        var lowest = QrPenalty.Score(best);
        for (var candidate = 1; candidate < Masks; candidate++)
        {
            var matrix = Masked(unmasked, level, candidate);
            var score = QrPenalty.Score(matrix);

            // Only a strictly lower score replaces the best, so that a tie stays with the lower mask.
            if (score < lowest)
            {
                (best, bestMask, lowest) = (matrix, candidate, score);
            }
        }

        return new QrCode(best, level, bestMask);
    }

    // The whole symbol, as it will be read, is what the penalty rules look at, so the format of the mask is drawn too.
    private static QrMatrix Masked(QrMatrix unmasked, QrErrorCorrection level, int mask)
    {
        var matrix = unmasked.Clone();
        matrix.ApplyMask(mask);
        matrix.DrawFormat(level, mask);
        return matrix;
    }
}
