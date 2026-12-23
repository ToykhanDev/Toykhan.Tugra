namespace Toykhan.Tugra.Tests;

public class QrMatrixTests
{
    // Version 1 as built: '#' a dark function module, '.' a light one, which includes the areas reserved for the format, '-' a data module.
    private static readonly string[] Version1 =
    [
        "#######..----.#######",
        "#.....#..----.#.....#",
        "#.###.#..----.#.###.#",
        "#.###.#..----.#.###.#",
        "#.###.#..----.#.###.#",
        "#.....#..----.#.....#",
        "#######.#.#.#.#######",
        ".........----........",
        "......#..----........",
        "------.--------------",
        "------#--------------",
        "------.--------------",
        "------#--------------",
        "........#------------",
        "#######..------------",
        "#.....#..------------",
        "#.###.#..------------",
        "#.###.#..------------",
        "#.###.#..------------",
        "#.....#..------------",
        "#######..------------",
    ];

    // The mask conditions of Thonky, "QR Mask Patterns Explained", written out for rows 0 to 11 and columns 0 to 5 of each mask, after which
    // every one of them repeats; '#' is a module that is flipped.
    private static readonly string[] MaskTiles =
    [
        "#.#.#./.#.#.#/#.#.#./.#.#.#/#.#.#./.#.#.#/#.#.#./.#.#.#/#.#.#./.#.#.#/#.#.#./.#.#.#",
        "######/....../######/....../######/....../######/....../######/....../######/......",
        "#..#../#..#../#..#../#..#../#..#../#..#../#..#../#..#../#..#../#..#../#..#../#..#..",
        "#..#../..#..#/.#..#./#..#../..#..#/.#..#./#..#../..#..#/.#..#./#..#../..#..#/.#..#.",
        "###.../###.../...###/...###/###.../###.../...###/...###/###.../###.../...###/...###",
        "######/#...../#..#../#.#.#./#..#../#...../######/#...../#..#../#.#.#./#..#../#.....",
        "######/###.../##.##./#.#.#./#.##.#/#...##/######/###.../##.##./#.#.#./#.##.#/#...##",
        "#.#.#./...###/#...##/.#.#.#/###.../.###../#.#.#./...###/#...##/.#.#.#/###.../.###..",
    ];

    [Fact]
    public void Data_modules_hold_every_codeword_and_the_remainder_bits()
    {
        for (var version = 1; version <= 40; version++)
        {
            var matrix = new QrMatrix(version);
            var total = QrTables.Blocks(version, QrErrorCorrection.Low).TotalCodewords;

            Assert.Equal(version, matrix.Version);
            Assert.Equal(17 + (4 * version), matrix.Size);
            var expected = (8 * total) + QrTables.RemainderBits(version);
            Assert.True(expected == matrix.DataModuleCount, $"{version}: expected {expected}, got {matrix.DataModuleCount}");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(41)]
    public void A_version_outside_the_range_is_refused(int version)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new QrMatrix(version));

        Assert.Equal("version", exception.ParamName);
    }

    [Fact]
    public void Function_patterns_of_version_1()
    {
        var matrix = new QrMatrix(1);

        Assert.Equal(Version1, Draw(matrix));
        Assert.Equal((21 * 21) - 208, Modules(matrix).Count(module => matrix.IsFunction(module.X, module.Y)));
        Assert.Equal(208, matrix.DataModuleCount);
    }

    [Fact]
    public void Alignment_patterns_are_left_out_where_the_finders_are()
    {
        // Version 7 has the centers 6, 22 and 38: of the nine pairs, the three in the corners of the finders are left out, and two lie on the
        // timing patterns.
        var matrix = new QrMatrix(7);
        string[] pattern = ["#####", "#...#", "#.#.#", "#...#", "#####"];
        (int X, int Y)[] centers = [(22, 6), (6, 22), (22, 22), (38, 22), (22, 38), (38, 38)];

        foreach (var (x, y) in centers)
        {
            Assert.Equal(pattern, Draw(matrix, x - 2, y - 2, 5, 5));
        }

        // Where the other three would be, around (6,6), (38,6) and (6,38), there is what the finders, their separators, the timing patterns and
        // the reserved areas put there.
        Assert.Equal(["#.#..", "..#..", "###.#", ".....", "..#.."], Draw(matrix, 4, 4, 5, 5));
        Assert.Equal(["..#.#", "..#..", "#.###", "-....", "-...."], Draw(matrix, 36, 4, 5, 5));
        Assert.Equal(["..#--", "....#", "###..", "..#..", "#.#.."], Draw(matrix, 4, 36, 5, 5));
    }

    [Fact]
    public void Version_7_has_its_two_version_blocks()
    {
        // Thonky, "Format and Version Information": the string of version 7, the highest bit first, and the places of its bits, 0 the lowest.
        const string published = "000111110010010100";
        var matrix = new QrMatrix(7);
        var size = matrix.Size;

        for (var bit = 0; bit < 18; bit++)
        {
            var (near, far) = (bit / 3, size - 11 + (bit % 3));
            Assert.True(matrix.IsFunction(near, far) && !matrix[near, far], $"bottom left {bit}");
            Assert.True(matrix.IsFunction(far, near) && !matrix[far, near], $"top right {bit}");
        }

        matrix.DrawVersion();

        for (var bit = 0; bit < 18; bit++)
        {
            var (near, far) = (bit / 3, size - 11 + (bit % 3));
            var dark = published[17 - bit] == '1';
            Assert.True(dark == matrix[near, far], $"bottom left {bit}");
            Assert.True(dark == matrix[far, near], $"top right {bit}");
        }
    }

    [Fact]
    public void A_version_below_7_has_no_version_blocks()
    {
        var matrix = new QrMatrix(6);
        var before = Values(matrix);

        matrix.DrawVersion();

        Assert.Equal(before, Values(matrix));
        Assert.False(matrix.IsFunction(0, matrix.Size - 11));
        Assert.False(matrix.IsFunction(matrix.Size - 11, 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Format_bits_sit_beside_the_finders(int version)
    {
        // The format string of level L and mask 4 in Thonky, the highest bit first.
        const string published = "110011000101111";
        var matrix = new QrMatrix(version);
        var size = matrix.Size;
        (int X, int Y)[] topLeft =
            [(0, 8), (1, 8), (2, 8), (3, 8), (4, 8), (5, 8), (7, 8), (8, 8), (8, 7), (8, 5), (8, 4), (8, 3), (8, 2), (8, 1), (8, 0)];
        (int X, int Y)[] split =
        [
            (8, size - 1), (8, size - 2), (8, size - 3), (8, size - 4), (8, size - 5), (8, size - 6), (8, size - 7),
            (size - 8, 8), (size - 7, 8), (size - 6, 8), (size - 5, 8), (size - 4, 8), (size - 3, 8), (size - 2, 8), (size - 1, 8),
        ];

        // Another format first: drawing again replaces every bit.
        matrix.DrawFormat(QrErrorCorrection.Quartile, 1);
        matrix.DrawFormat(QrErrorCorrection.Low, 4);

        for (var i = 0; i < published.Length; i++)
        {
            var dark = published[i] == '1';
            Assert.True(matrix.IsFunction(topLeft[i].X, topLeft[i].Y) && dark == matrix[topLeft[i].X, topLeft[i].Y], $"top left {i}");
            Assert.True(matrix.IsFunction(split[i].X, split[i].Y) && dark == matrix[split[i].X, split[i].Y], $"split {i}");
        }

        // The dark module is not one of the format bits.
        Assert.True(matrix[8, (4 * version) + 9]);
    }

    [Fact]
    public void Mask_conditions_at_the_corners()
    {
        // (0,0), (1,0), (0,1) and (5,7), each as column and row.
        string[] expected = ["#..#", "##..", "#.#.", "#..#", "####", "###.", "###.", "#..#"];

        for (var mask = 0; mask < 8; mask++)
        {
            bool[] flips = [QrMask.Flips(mask, 0, 0), QrMask.Flips(mask, 1, 0), QrMask.Flips(mask, 0, 1), QrMask.Flips(mask, 5, 7)];

            Assert.Equal(expected[mask], string.Concat(flips.Select(flip => flip ? '#' : '.')));
        }
    }

    [Fact]
    public void Mask_conditions_follow_the_published_formulas()
    {
        for (var mask = 0; mask < 8; mask++)
        {
            var rows = Enumerable.Range(0, 12)
                .Select(y => string.Concat(Enumerable.Range(0, 6).Select(x => QrMask.Flips(mask, x, y) ? '#' : '.')));

            Assert.Equal(MaskTiles[mask], string.Join('/', rows));
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public void A_mask_outside_the_range_is_refused(int mask)
    {
        var condition = Assert.Throws<ArgumentOutOfRangeException>(() => QrMask.Flips(mask, 0, 0));
        var applied = Assert.Throws<ArgumentOutOfRangeException>(() => new QrMatrix(1).ApplyMask(mask));

        Assert.Equal("mask", condition.ParamName);
        Assert.Equal("mask", applied.ParamName);
    }

    [Fact]
    public void A_mask_flips_only_the_data_modules()
    {
        var matrix = new QrMatrix(7);
        matrix.Place(Pattern(7));

        for (var mask = 0; mask < 8; mask++)
        {
            var masked = matrix.Clone();
            masked.ApplyMask(mask);

            foreach (var (x, y) in Modules(matrix))
            {
                var flipped = !matrix.IsFunction(x, y) && QrMask.Flips(mask, x, y);
                Assert.True(masked[x, y] == (matrix[x, y] ^ flipped), $"mask {mask} at ({x},{y})");
            }
        }
    }

    [Theory]
    [InlineData(0, 20, 20)]
    [InlineData(1, 19, 20)]
    [InlineData(2, 20, 19)]
    [InlineData(3, 19, 19)]
    [InlineData(23, 19, 9)] // the top of the first column, below the format area
    [InlineData(24, 18, 9)] // and down the second
    [InlineData(25, 17, 9)]
    [InlineData(47, 17, 20)]
    [InlineData(96, 12, 20)] // up the fifth, from the bottom edge
    [InlineData(122, 12, 7)]
    [InlineData(123, 11, 7)]
    [InlineData(124, 12, 5)] // the row of the timing pattern is stepped over
    [InlineData(176, 8, 12)]
    [InlineData(177, 7, 12)]
    [InlineData(184, 5, 9)] // the column of the timing pattern is no half of a column pair
    [InlineData(185, 4, 9)]
    [InlineData(207, 0, 12)]
    public void Codewords_are_placed_in_the_zigzag(int bit, int x, int y)
    {
        var codewords = new byte[26];
        codewords[bit / 8] = (byte)(0x80 >> (bit % 8));
        var matrix = new QrMatrix(1);

        matrix.Place(codewords);

        Assert.Equal([(x, y)], Modules(matrix).Where(module => !matrix.IsFunction(module.X, module.Y) && matrix[module.X, module.Y]));
    }

    [Fact]
    public void The_remainder_bits_are_left_light()
    {
        // Version 2 has 7 remainder bits, the last modules of the last column pair.
        var matrix = new QrMatrix(2);
        matrix.Place(Enumerable.Repeat((byte)0xFF, 44).ToArray());

        var light = Modules(matrix).Where(module => !matrix.IsFunction(module.X, module.Y) && !matrix[module.X, module.Y]);

        Assert.Equal([(0, 13), (0, 14), (1, 14), (0, 15), (1, 15), (0, 16), (1, 16)], light.OrderBy(m => m.Y).ThenBy(m => m.X));
    }

    [Fact]
    public void Placing_again_replaces_every_data_module()
    {
        var matrix = new QrMatrix(2);
        matrix.Place(Enumerable.Repeat((byte)0xFF, 44).ToArray());

        matrix.Place(new byte[44]);

        // Draw shows the function modules, which placing leaves as they are; the data modules are all light again.
        Assert.Equal(Draw(new QrMatrix(2)), Draw(matrix));
        Assert.DoesNotContain(Modules(matrix), module => !matrix.IsFunction(module.X, module.Y) && matrix[module.X, module.Y]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    [InlineData(27)]
    public void Codewords_of_another_length_are_refused(int length)
    {
        var exception = Assert.Throws<ArgumentException>(() => new QrMatrix(1).Place(new byte[length]));

        Assert.Equal("codewords", exception.ParamName);
    }

    [Fact]
    public void A_clone_is_independent()
    {
        var matrix = new QrMatrix(2);
        var before = Values(matrix);
        var clone = matrix.Clone();

        clone.Place(Enumerable.Repeat((byte)0xFF, 44).ToArray());
        clone.DrawFormat(QrErrorCorrection.High, 0);

        Assert.Equal(before, Values(matrix));
        Assert.NotEqual(before, Values(clone));
        Assert.Equal(matrix.Version, clone.Version);
        Assert.Equal(matrix.Size, clone.Size);
        Assert.Equal(matrix.DataModuleCount, clone.DataModuleCount);
        Assert.True(clone.IsFunction(0, 0));
    }

    private static byte[] Pattern(int version)
    {
        var codewords = new byte[QrTables.Blocks(version, QrErrorCorrection.Low).TotalCodewords];
        new Random(version).NextBytes(codewords);
        return codewords;
    }

    private static IEnumerable<(int X, int Y)> Modules(QrMatrix matrix) =>
        from y in Enumerable.Range(0, matrix.Size)
        from x in Enumerable.Range(0, matrix.Size)
        select (x, y);

    // Every module, the data modules too, which Draw does not show.
    private static bool[] Values(QrMatrix matrix) => Modules(matrix).Select(module => matrix[module.X, module.Y]).ToArray();

    private static string[] Draw(QrMatrix matrix) => Draw(matrix, 0, 0, matrix.Size, matrix.Size);

    private static string[] Draw(QrMatrix matrix, int left, int top, int width, int height) =>
        Enumerable.Range(top, height)
            .Select(y => string.Concat(
                Enumerable.Range(left, width).Select(x => matrix.IsFunction(x, y) ? (matrix[x, y] ? '#' : '.') : '-')))
            .ToArray();
}
