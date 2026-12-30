namespace Toykhan.Tugra;

/// <summary>
/// Chooses the code sets of a Code 128 barcode. The fewest symbols for the rest of the text are computed from its end to its start, for each of
/// the three sets; then the text is written from its start, taking at every position the first choice that needs that few.
/// </summary>
internal static class Code128Planner
{
    private const int SetA = 0;
    private const int SetB = 1;
    private const int SetC = 2;
    private const int SetCount = 3;

    private const int Shift = 98;
    private const int StartA = 103;

    // More than any plan needs, and small enough to add to.
    private const int Impossible = int.MaxValue / 2;

    // The order in which the start set and a change of set are tried; it decides between codes of the same length.
    private static ReadOnlySpan<byte> Order => [SetC, SetB, SetA];

    // The symbol that changes to set A, B or C.
    private static ReadOnlySpan<byte> ChangeTo => [101, 100, 99];

    /// <summary>The start symbol and the symbols of the data, without the check symbol and the stop.</summary>
    /// <param name="text">ASCII text, at least one character.</param>
    public static List<int> Plan(string text)
    {
        var cost = Costs(text);

        var set = (int)Order[0];
        foreach (var other in Order)
        {
            if (cost[other] < cost[set])
            {
                set = other;
            }
        }

        var symbols = new List<int> { StartA + set };
        var index = 0;
        while (index < text.Length)
        {
            var needed = cost[(SetCount * index) + set];
            var length = Keep(text, index, set, out var value);
            if (length > 0 && 1 + cost[(SetCount * (index + length)) + set] == needed)
            {
                symbols.Add(value);
                index += length;
            }
            else if (TryShift(text[index], set, out value) && 2 + cost[(SetCount * (index + 1)) + set] == needed)
            {
                symbols.Add(Shift);
                symbols.Add(value);
                index++;
            }
            else
            {
                foreach (var other in Order)
                {
                    if (other != set && 1 + cost[(SetCount * index) + other] == needed)
                    {
                        set = other;
                        break;
                    }
                }

                symbols.Add(ChangeTo[set]);
            }
        }

        return symbols;
    }

    // At SetCount * index + set: the fewest symbols that encode the text from the index on, when the set is the current one.
    private static int[] Costs(string text)
    {
        var cost = new int[SetCount * (text.Length + 1)];
        Span<int> unchanged = stackalloc int[SetCount];
        for (var index = text.Length - 1; index >= 0; index--)
        {
            // First what keeping or shifting needs, then whether a change of set before that is shorter. Two changes in a row never are.
            for (var set = 0; set < SetCount; set++)
            {
                var length = Keep(text, index, set, out _);
                var best = length > 0 ? 1 + cost[(SetCount * (index + length)) + set] : Impossible;
                if (TryShift(text[index], set, out _))
                {
                    best = Math.Min(best, 2 + cost[(SetCount * (index + 1)) + set]);
                }

                unchanged[set] = best;
            }

            for (var set = 0; set < SetCount; set++)
            {
                var best = unchanged[set];
                for (var other = 0; other < SetCount; other++)
                {
                    if (other != set)
                    {
                        best = Math.Min(best, 1 + unchanged[other]);
                    }
                }

                cost[(SetCount * index) + set] = best;
            }
        }

        return cost;
    }

    // The characters that one symbol of the set takes at the index, and its value; 0 where the set does not have them.
    private static int Keep(string text, int index, int set, out int value)
    {
        if (set != SetC)
        {
            return TryValue(text[index], set, out value) ? 1 : 0;
        }

        if (index + 1 < text.Length && char.IsAsciiDigit(text[index]) && char.IsAsciiDigit(text[index + 1]))
        {
            value = (10 * (text[index] - '0')) + (text[index + 1] - '0');
            return 2;
        }

        value = 0;
        return 0;
    }

    // SHIFT takes one character of set B while in set A, and the other way round.
    private static bool TryShift(char character, int set, out int value)
    {
        value = 0;

        return set != SetC && TryValue(character, set == SetA ? SetB : SetA, out value);
    }

    // Set A has the ASCII characters 0 to 95, with the control characters after the others, and set B has 32 to 127.
    private static bool TryValue(char character, int set, out int value)
    {
        if (set == SetA)
        {
            value = character < ' ' ? character + 64 : character - ' ';
            return character < 96;
        }

        value = character - ' ';
        return character is >= ' ' and <= (char)127;
    }
}
