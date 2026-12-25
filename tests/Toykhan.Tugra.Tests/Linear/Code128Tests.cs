using System.Globalization;
using System.Text;

namespace Toykhan.Tugra.Tests;

public class Code128Tests
{
    [Fact]
    public void Wikipedia_is_encoded_in_set_B() => AssertSymbols("Wikipedia", 104, 55, 73, 75, 73, 80, 69, 68, 73, 65, 88, 106);

    [Fact]
    public void Six_digits_are_set_C() => AssertSymbols("123456", 105, 12, 34, 56, 44, 106);

    [Fact]
    public void An_odd_count_of_digits_starts_in_C_and_ends_in_B() => AssertSymbols("12345", 105, 12, 34, 100, 21, 54, 106);

    [Fact]
    public void A_tab_starts_in_set_A() => AssertSymbols("A\tB", 103, 33, 73, 34, 75, 106);

    [Fact]
    public void One_control_character_in_lower_case_text_is_shifted() => AssertSymbols("ab\tcd", 104, 65, 66, 98, 73, 67, 68, 85, 106);

    // Of the codes of the same length one is chosen: the start is C, B or A in this order, and at a position the set is kept, then one
    // character is shifted, then the set is changed to C, B or A in this order.
    [Theory]
    [InlineData("A", new[] { 104, 33 })]
    [InlineData("\ta", new[] { 104, 98, 73, 65 })]
    [InlineData("a12", new[] { 104, 65, 17, 18 })]
    [InlineData("a\t", new[] { 104, 65, 98, 73 })]
    [InlineData("1234A", new[] { 105, 12, 34, 100, 33 })]
    public void The_first_of_the_shortest_codes_is_chosen(string text, int[] startAndData)
    {
        var symbols = Code128.Encode(text).Symbols;

        Assert.Equal(startAndData, symbols.Take(symbols.Count - 2));
    }

    // The control characters are in set A only and the characters from 96 on in set B only.
    [Theory]
    [InlineData(0, 103, 64)]
    [InlineData(31, 103, 95)]
    [InlineData(32, 104, 0)]
    [InlineData(95, 104, 63)]
    [InlineData(96, 104, 64)]
    [InlineData(127, 104, 95)]
    public void The_ends_of_the_sets_have_their_values(int character, int start, int value)
    {
        var symbols = Code128.Encode(((char)character).ToString()).Symbols;

        Assert.Equal(new[] { start, value, (start + value) % 103, 106 }, symbols);
    }

    [Fact]
    public void The_plan_is_as_short_as_every_possible_code()
    {
        var random = new Random(128);
        const string alphabet = "01Aa\t -_`\u001f\u007f";
        for (var run = 0; run < 2000; run++)
        {
            var text = string.Create(random.Next(1, 9), random, (characters, source) =>
            {
                for (var i = 0; i < characters.Length; i++)
                {
                    characters[i] = alphabet[source.Next(alphabet.Length)];
                }
            });

            var symbols = Code128.Encode(text).Symbols;

            Assert.Equal(text, Read(symbols));
            // Without the check symbol and the stop.
            Assert.Equal(Shortest(text), symbols.Count - 2);
        }
    }

    // A tab is in set A only and a small letter in set B only. After each of them every character shows whether the set has it: a set that
    // lacks one takes more symbols, and a set that has one too many writes another character.
    [Fact]
    public void Every_character_next_to_one_of_set_A_or_B_takes_the_fewest_symbols()
    {
        foreach (var first in "\ta")
        {
            for (var character = 0; character < 128; character++)
            {
                var text = string.Concat(first, (char)character);

                var symbols = Code128.Encode(text).Symbols;

                Assert.Equal(text, Read(symbols));
                Assert.Equal(Shortest(text), symbols.Count - 2);
            }
        }
    }

    [Fact]
    public void Every_ASCII_character_is_read_back_among_digits()
    {
        var text = new StringBuilder();
        for (var character = 0; character < 128; character++)
        {
            text.Append((char)character).Append('7', character % 7);
        }

        Assert.Equal(text.ToString(), Read(Code128.Encode(text.ToString()).Symbols));
    }

    [Fact]
    public void A_text_of_more_than_65535_characters_is_refused_before_it_is_read()
    {
        // The character that could not be encoded shows that the length is looked at first.
        var error = Assert.Throws<ArgumentException>(() => Code128.Encode(new string('a', 65_535) + "\u00e7"));

        Assert.Equal("text", error.ParamName);
        Assert.StartsWith("The text has 65536 characters; a Code 128 symbol takes at most 65535 here.", error.Message);
    }

    [Fact]
    public void The_check_symbol_of_a_long_text_is_right()
    {
        // The longest text that is taken.
        const int length = 65_535;

        var symbols = Code128.Encode(new string('~', length)).Symbols;

        // The weighted sum is far above the range of int.
        var sum = 104 + (94L * length * (length + 1) / 2);
        Assert.Equal(length + 3, symbols.Count);
        Assert.Equal((int)(sum % 103), symbols[^2]);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("123456")]
    [InlineData("KTB-2026-00042")]
    [InlineData("Raf 12\tKoli 3")]
    public void ModuleCount_is_eleven_per_symbol_plus_thirteen(string text)
    {
        var code = Code128.Encode(text);

        // The stop has 13 modules and every other symbol 11.
        Assert.Equal((11 * (code.Symbols.Count - 1)) + 13, code.ModuleCount);
        Assert.Equal(code.ModuleCount, code.Widths.Sum());
    }

    [Fact]
    public void The_widths_are_those_of_the_symbols_from_the_first_bar_to_the_last()
    {
        var code = Code128.Encode("Raf 12\tKoli 3");

        var expected = new List<int>();
        foreach (var symbol in code.Symbols)
        {
            foreach (var width in Code128Table.Widths(symbol))
            {
                expected.Add(width);
            }
        }

        Assert.Equal(expected, code.Widths);
        // Bars and spaces alternate, so an odd count ends with a bar.
        Assert.Equal(1, code.Widths.Count % 2);
    }

    [Fact]
    public void The_widths_cannot_be_changed()
    {
        var widths = Assert.IsAssignableFrom<IList<int>>(Code128.Encode("Raf 12").Widths);

        Assert.True(widths.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => widths[0] = 4);
    }

    [Fact]
    public void The_text_is_that_of_the_input_and_each_quiet_zone_is_ten_modules()
    {
        LinearBarcode code = Code128.Encode("KTB-2026-00042");

        Assert.Equal("KTB-2026-00042", code.Text);
        Assert.Equal(10, code.QuietZoneLeft);
        Assert.Equal(10, code.QuietZoneRight);
    }

    // The strings are written here and not as theory data: an attribute cannot hold half of a surrogate pair.
    [Fact]
    public void A_character_above_127_is_refused_with_its_index()
    {
        (string Text, string Character, int Index)[] cases =
        [
            ("Kit\U000000E7", "U+00E7", 3),
            ("\U00000080", "U+0080", 0),
            ("12\U000000E7\U000000FC", "U+00E7", 2),
            ("Raf \U0001F4DA", "U+1F4DA", 4),
            ("ab" + (char)0xD83D, "U+D83D", 2),
            (new string([(char)0xDCDA, 'a']), "U+DCDA", 0),
        ];

        foreach (var (text, character, index) in cases)
        {
            var error = Assert.Throws<ArgumentException>(() => Code128.Encode(text));

            Assert.Equal("text", error.ParamName);
            Assert.StartsWith($"The character {character} at index {index} cannot be put in a Code 128 symbol.", error.Message);
        }
    }

    [Fact]
    public void Empty_text_is_refused()
    {
        var error = Assert.Throws<ArgumentException>(() => Code128.Encode(""));

        Assert.Equal("text", error.ParamName);
        Assert.StartsWith("The text is empty; a Code 128 symbol needs at least one character.", error.Message);
    }

    [Fact]
    public void No_text_is_refused()
    {
        var error = Assert.Throws<ArgumentNullException>(() => Code128.Encode(null!));

        Assert.Equal("text", error.ParamName);
    }

    private static void AssertSymbols(string text, params int[] expected) => Assert.Equal(expected, Code128.Encode(text).Symbols);

    // Reads the symbols as a scanner does, so that a short plan is also a right one.
    private static string Read(IReadOnlyList<int> symbols)
    {
        Assert.Equal(106, symbols[^1]);
        long sum = symbols[0];
        for (var i = 1; i < symbols.Count - 2; i++)
        {
            sum += (long)i * symbols[i];
        }

        Assert.Equal((int)(sum % 103), symbols[^2]);

        var set = "ABC"[symbols[0] - 103];
        var shifted = false;
        var text = new StringBuilder();
        for (var i = 1; i < symbols.Count - 2; i++)
        {
            var value = symbols[i];
            if (set == 'C' && value < 100)
            {
                text.Append(value.ToString("00", CultureInfo.InvariantCulture));
            }
            else if (value == 98 && !shifted)
            {
                shifted = true;
            }
            else if (value == 99)
            {
                set = 'C';
            }
            else if (value == 100 && set != 'B')
            {
                set = 'B';
            }
            else if (value == 101 && set != 'A')
            {
                set = 'A';
            }
            else
            {
                // The other values are function characters, which are never written.
                Assert.InRange(value, 0, 95);
                var current = shifted ? (set == 'A' ? 'B' : 'A') : set;
                shifted = false;
                text.Append((char)(current == 'A' && value >= 64 ? value - 64 : value + 32));
            }
        }

        return text.ToString();
    }

    // The fewest symbols, the start included, of all codes of the text: every start, keeping the set, shifting and every change of set.
    private static int Shortest(string text)
    {
        var known = new Dictionary<(int Index, char Set, bool Changed), int>();

        return 1 + "ABC".Min(set => Search(0, set, changed: false));

        int Search(int index, char set, bool changed)
        {
            if (index == text.Length)
            {
                return 0;
            }

            if (known.TryGetValue((index, set, changed), out var best))
            {
                return best;
            }

            best = 1000;
            if (set == 'C')
            {
                if (index + 1 < text.Length && char.IsAsciiDigit(text[index]) && char.IsAsciiDigit(text[index + 1]))
                {
                    best = 1 + Search(index + 2, set, changed: false);
                }
            }
            else
            {
                if (Holds(set, text[index]))
                {
                    best = 1 + Search(index + 1, set, changed: false);
                }

                if (Holds(set == 'A' ? 'B' : 'A', text[index]))
                {
                    best = Math.Min(best, 2 + Search(index + 1, set, changed: false));
                }
            }

            // Two changes in a row are never shorter than one, so a change is followed by data.
            if (!changed)
            {
                foreach (var other in "ABC")
                {
                    if (other != set)
                    {
                        best = Math.Min(best, 1 + Search(index, other, changed: true));
                    }
                }
            }

            known.Add((index, set, changed), best);

            return best;
        }

        static bool Holds(char set, char character) => set == 'A' ? character <= 95 : character is >= ' ' and <= (char)127;
    }
}
