using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>Divides the data codewords into blocks, adds the correction codewords of each and puts them in the order of the symbol.</summary>
internal static class QrCodewords
{
    /// <summary>The codewords of a symbol in the order in which they are placed in it.</summary>
    /// <param name="dataCodewords">All data codewords of the symbol, in the order of the blocks.</param>
    /// <param name="version">The version of the symbol.</param>
    /// <param name="level">The error correction level of the symbol.</param>
    /// <returns>The first data codeword of each block, then the second of each and so on, followed by the correction codewords likewise.</returns>
    /// <exception cref="ArgumentException">The number of data codewords is not the one of the version and level.</exception>
    internal static byte[] Interleave(byte[] dataCodewords, int version, QrErrorCorrection level)
    {
        var layout = QrTables.Blocks(version, level);
        if (dataCodewords.Length != layout.DataCodewords)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture,
                $"Version {version} at level {level} has {layout.DataCodewords} data codewords, not {dataCodewords.Length}.");
            throw new ArgumentException(message, nameof(dataCodewords));
        }

        var data = new ReadOnlyMemory<byte>[layout.Blocks];
        var correction = new byte[layout.Blocks][];
        var start = 0;
        for (var block = 0; block < layout.Blocks; block++)
        {
            var length = block < layout.Group1Blocks ? layout.Group1DataCodewords : layout.Group2DataCodewords;
            data[block] = dataCodewords.AsMemory(start, length);
            correction[block] = ReedSolomon.Remainder(data[block].Span, layout.EccPerBlock);
            start += length;
        }

        var codewords = new byte[layout.TotalCodewords];
        var position = 0;

        // The blocks of the second group are one codeword longer; their last ones follow when the first group has run out.
        for (var i = 0; i < Math.Max(layout.Group1DataCodewords, layout.Group2DataCodewords); i++)
        {
            foreach (var block in data)
            {
                if (i < block.Length)
                {
                    codewords[position++] = block.Span[i];
                }
            }
        }

        for (var i = 0; i < layout.EccPerBlock; i++)
        {
            foreach (var block in correction)
            {
                codewords[position++] = block[i];
            }
        }

        return codewords;
    }
}
