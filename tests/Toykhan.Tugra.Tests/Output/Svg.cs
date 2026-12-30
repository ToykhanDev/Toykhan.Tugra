using System.Globalization;
using System.Text.RegularExpressions;

namespace Toykhan.Tugra.Tests;

internal static partial class Svg
{
    // The sub-paths of the path of a code, each of which has to be a rectangle and nothing but rectangles may be there.
    internal static List<(int X, int Y, int Width, int Height)> Rectangles(string svg)
    {
        var data = PathData().Match(svg).Groups[1].Value;
        var rectangles = Rectangle().Matches(data);
        Assert.Equal(data, string.Concat(rectangles.Select(match => match.Value)));

        return rectangles
            .Select(match => (Number(match, 1), Number(match, 2), Number(match, 3), Number(match, 4)))
            .ToList();

        static int Number(Match match, int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("<path d=\"([^\"]*)\"")]
    private static partial Regex PathData();

    [GeneratedRegex(@"M(\d+) (\d+)h(\d+)v(\d+)h-\3z")]
    private static partial Regex Rectangle();
}
