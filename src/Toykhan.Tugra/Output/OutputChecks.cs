using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>The checks of the options that every written form of a code has; all of them come from the parameter <c>options</c>.</summary>
internal static class OutputChecks
{
    /// <summary>Refuses colors with which the code would not be seen.</summary>
    /// <exception cref="ArgumentException">The foreground is transparent, or has the color of the background that it cannot differ from.</exception>
    internal static void Colors(CodeColor foreground, CodeColor background)
    {
        if (foreground.A == 0)
        {
            throw new ArgumentException("The foreground is transparent; the code would not be seen.", "options");
        }

        // Over an opaque background a see-through foreground of the same color gives that color again.
        var hidden = background.A == 255 && (foreground.R, foreground.G, foreground.B) == (background.R, background.G, background.B);
        if (foreground == background || hidden)
        {
            throw new ArgumentException("The foreground and the background are the same color; the code would not be seen.", "options");
        }
    }

    /// <summary>Refuses a quiet zone below 0; null is the standard one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The quiet zone is below 0.</exception>
    internal static void QuietZone(int? quietZone)
    {
        if (quietZone < 0)
        {
            throw OutOfRange(quietZone.Value, "QuietZone must be 0 or more, or null.");
        }
    }

    /// <summary>Refuses bars of no height; null is the standard height.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The height is below 1.</exception>
    internal static void BarHeight(int? barHeight)
    {
        if (barHeight < 1)
        {
            throw OutOfRange(barHeight.Value, "BarHeight must be 1 or more, or null.");
        }
    }

    /// <summary>The error of an option that is out of its range.</summary>
    internal static ArgumentOutOfRangeException OutOfRange(object value, string message) => new("options", value, message);

    /// <summary>The width of an image of a content and two quiet zones, refused when it does not fit a number of modules.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The image would be wider than <see cref="int.MaxValue"/> modules.</exception>
    internal static int Width(int content, int quietLeft, int quietRight)
    {
        var width = (long)content + quietLeft + quietRight;
        if (width > int.MaxValue)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture, $"The image would be {width} modules wide; the limit is {int.MaxValue}.");
            throw OutOfRange(Math.Max(quietLeft, quietRight), message);
        }

        return (int)width;
    }
}
