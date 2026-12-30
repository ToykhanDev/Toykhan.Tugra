namespace Toykhan.Tugra.Tests;

// The rules of Thonky, "Data Masking". Most symbols here are built by hand on a version 1 matrix: a checkerboard has no penalty at all, and
// an all-light symbol has no dark module that a pattern could be made of by chance.
public class QrPenaltyTests
{
    [Fact]
    public void A_checkerboard_has_no_penalty()
    {
        var matrix = Checkerboard();

        Assert.Equal(0, QrPenalty.Rule1(matrix));
        Assert.Equal(0, QrPenalty.Rule2(matrix));
        Assert.Equal(0, QrPenalty.Rule3(matrix));
        Assert.Equal(0, QrPenalty.Rule4(matrix));
        Assert.Equal(0, QrPenalty.Score(matrix));
    }

    [Fact]
    public void Rule1_counts_a_run_of_seven_as_five()
    {
        var matrix = Checkerboard();
        Line(matrix, vertical: false, line: 0, start: 0, "#######.");

        Assert.Equal(5, QrPenalty.Rule1(matrix));
    }

    [Theory]
    [InlineData("####.", 0)]
    [InlineData("#####.", 3)]
    [InlineData("######.", 4)]
    public void A_run_scores_from_its_fifth_module(string run, int score)
    {
        foreach (var vertical in (bool[])[false, true])
        {
            var matrix = Checkerboard();
            Line(matrix, vertical, line: 0, start: 0, run);

            Assert.Equal(score, QrPenalty.RunPenalty(matrix, vertical));
            Assert.Equal(0, QrPenalty.RunPenalty(matrix, !vertical));
            Assert.Equal(score, QrPenalty.Rule1(matrix));
        }
    }

    [Fact]
    public void A_run_that_ends_at_the_edge_counts()
    {
        var matrix = Checkerboard();
        Line(matrix, vertical: false, line: 20, start: 15, ".#####");

        Assert.Equal(3, QrPenalty.Rule1(matrix));
    }

    [Fact]
    public void Each_run_of_a_line_counts()
    {
        var matrix = Checkerboard();
        Line(matrix, vertical: false, line: 0, start: 0, "#####.#####.");

        Assert.Equal(6, QrPenalty.Rule1(matrix));
    }

    [Fact]
    public void Runs_of_light_modules_count_like_dark_ones()
    {
        // Every one of the 21 rows and 21 columns is one run of 21: 3 for the first five and 16 more.
        Assert.Equal(42 * 19, QrPenalty.Rule1(Light()));
    }

    [Fact]
    public void Rule2_counts_a_3x3_block_as_four_blocks()
    {
        var matrix = Checkerboard();
        Block(matrix, left: 5, top: 5, width: 3, height: 3);

        Assert.Equal(12, QrPenalty.Rule2(matrix));
    }

    [Fact]
    public void Rule2_counts_overlapping_blocks_up_to_the_edges()
    {
        var matrix = Checkerboard();
        Block(matrix, left: 18, top: 19, width: 3, height: 2);

        Assert.Equal(6, QrPenalty.Rule2(matrix));
        Assert.Equal(3 * 20 * 20, QrPenalty.Rule2(Light()));
    }

    [Fact]
    public void Rule3_finds_the_pattern_in_a_row_and_a_column()
    {
        var matrix = Light();
        Line(matrix, vertical: false, line: 2, start: 0, "#.###.#....");
        Line(matrix, vertical: true, line: 15, start: 10, "....#.###.#");

        Assert.Equal(80, QrPenalty.Rule3(matrix));
    }

    [Fact]
    public void A_pattern_with_light_modules_on_both_sides_counts_twice()
    {
        var matrix = Light();
        Line(matrix, vertical: false, line: 9, start: 3, "....#.###.#....");

        Assert.Equal(80, QrPenalty.Rule3(matrix));
    }

    [Fact]
    public void The_quiet_zone_is_no_part_of_the_pattern()
    {
        // At the edge of the symbol, three light modules and a dark one follow: the light modules outside do not make up for them.
        foreach (var vertical in (bool[])[false, true])
        {
            var matrix = Light();
            Line(matrix, vertical, line: 0, start: 0, "#.###.#...#");
            Line(matrix, vertical, line: 20, start: 10, "#...#.###.#");

            Assert.Equal(0, QrPenalty.Rule3(matrix));
        }
    }

    [Fact]
    public void Rule4_of_an_all_dark_symbol_is_100()
    {
        Assert.Equal(100, QrPenalty.Rule4(Symbol((_, _) => true)));
        Assert.Equal(100, QrPenalty.Rule4(Light()));
    }

    // Thonky takes the multiples of five before and after the percentage of dark modules, the distance of each from 50 in fives, and ten
    // times the smaller one.
    [Fact]
    public void Rule4_follows_the_steps_of_the_tutorial_for_every_dark_count()
    {
        for (var version = 1; version <= 40; version++)
        {
            var total = (17 + (4 * version)) * (17 + (4 * version));
            for (var dark = 0; dark <= total; dark++)
            {
                var previous = 5 * (20 * dark / total);
                var next = 5 * (((20 * dark) + total - 1) / total);
                var expected = 10 * Math.Min(Math.Abs(previous - 50) / 5, Math.Abs(next - 50) / 5);

                var actual = QrPenalty.Balance(dark, total);
                if (expected != actual)
                {
                    Assert.Fail($"{dark} of {total}: expected {expected}, got {actual}");
                }
            }
        }
    }

    // The text of the tutorial states the scores of its examples of rules 1 and 3 (92 and 88, and 80), but shows their symbol only in pictures,
    // so that it cannot be built here. Its example of rule 4 is a count: 213 dark of 441 modules.
    [Fact]
    public void Penalties_of_the_tutorial_example()
    {
        var matrix = Symbol((x, y) => (21 * y) + x < 213);

        Assert.Equal(0, QrPenalty.Balance(213, 441));
        Assert.Equal(0, QrPenalty.Rule4(matrix));
    }

    // The symbol of HELLO WORLD at 1-Q with mask 0, with its format. The expected scores were counted apart from this code.
    [Fact]
    public void Penalties_of_a_whole_symbol()
    {
        var matrix = QrCode.Encode("HELLO WORLD", new QrOptions { ErrorCorrection = QrErrorCorrection.Quartile, Mask = 0 }).Matrix;

        Assert.Equal(85, QrPenalty.RunPenalty(matrix, vertical: false));
        Assert.Equal(92, QrPenalty.RunPenalty(matrix, vertical: true));
        Assert.Equal(177, QrPenalty.Rule1(matrix));
        Assert.Equal(90, QrPenalty.Rule2(matrix));
        Assert.Equal(80, QrPenalty.Rule3(matrix));
        Assert.Equal(0, QrPenalty.Rule4(matrix));
        Assert.Equal(347, QrPenalty.Score(matrix));
    }

    // The first text has one mask with the lowest penalty, mask 2; for the second, masks 5 and 6 are equally low. The third is put in version
    // 7, where the version blocks are part of what is scored: without them mask 0 would win. The next seven let each of the other masks win
    // alone, so that none of the eight can be left out. For the last text, rule 4 decides: mask 0 scores 344 and mask 6 scores 348, ten of
    // which are of rule 4, so that without it mask 6 would win.
    [Theory]
    [InlineData("Shelf 2", 1, 1, 2)]
    [InlineData("Shelf 196", 1, 2, 5)]
    [InlineData("Shelf 140", 7, 1, 2)]
    [InlineData("Shelf 1", 1, 1, 0)]
    [InlineData("Shelf 10", 1, 1, 1)]
    [InlineData("Shelf 168", 1, 1, 3)]
    [InlineData("Shelf 36", 1, 1, 4)]
    [InlineData("Shelf 118", 1, 1, 5)]
    [InlineData("Shelf 18", 1, 1, 6)]
    [InlineData("Shelf 24", 1, 1, 7)]
    [InlineData("Shelf 209", 1, 1, 0)]
    public void The_lowest_penalty_wins_and_a_tie_takes_the_lower_mask(string text, int minVersion, int winners, int mask)
    {
        var fixedMasks = Enumerable.Range(0, 8)
            .Select(fixedMask => QrCode.Encode(text, new QrOptions { MinVersion = minVersion, Mask = fixedMask }))
            .ToArray();
        var scores = fixedMasks.Select(code => QrPenalty.Score(code.Matrix)).ToArray();
        var lowest = scores.Min();
        var expected = Array.IndexOf(scores, lowest);

        var chosen = QrCode.Encode(text, new QrOptions { MinVersion = minVersion });

        Assert.Equal(winners, scores.Count(score => score == lowest));
        Assert.Equal(mask, expected);
        Assert.Equal(expected, chosen.Mask);
        Assert.Equal(Modules(fixedMasks[expected]), Modules(chosen));
    }

    private static bool[] Modules(QrCode code) =>
        Enumerable.Range(0, code.Size).SelectMany(y => Enumerable.Range(0, code.Size).Select(x => code.IsDark(x, y))).ToArray();

    private static QrMatrix Checkerboard() => Symbol((x, y) => (x + y) % 2 == 0);

    private static QrMatrix Light() => Symbol((_, _) => false);

    // Every module of a version 1 matrix, the function modules too, as the given rule has it.
    private static QrMatrix Symbol(Func<int, int, bool> dark)
    {
        var matrix = new QrMatrix(1);
        for (var y = 0; y < matrix.Size; y++)
        {
            for (var x = 0; x < matrix.Size; x++)
            {
                matrix[x, y] = dark(x, y);
            }
        }

        return matrix;
    }

    // Writes the modules of a row or a column from a start: '#' dark, '.' light.
    private static void Line(QrMatrix matrix, bool vertical, int line, int start, string modules)
    {
        for (var i = 0; i < modules.Length; i++)
        {
            var (x, y) = vertical ? (line, start + i) : (start + i, line);
            matrix[x, y] = modules[i] == '#';
        }
    }

    private static void Block(QrMatrix matrix, int left, int top, int width, int height)
    {
        for (var y = top; y < top + height; y++)
        {
            Line(matrix, vertical: false, y, left, new string('#', width));
        }
    }
}
