using System.Globalization;

namespace Toykhan.Tugra;

/// <summary>
/// The checks that the written forms of a code share: of the stream that one is written to, and of the options, whose errors all name the
/// parameter <c>options</c>.
/// </summary>
internal static class OutputChecks
{
    /// <summary>Refuses a stream that nothing can be written to; it is called before the image is made.</summary>
    /// <exception cref="ArgumentNullException">The stream is null.</exception>
    /// <exception cref="ArgumentException">The stream cannot be written to.</exception>
    internal static void WritableStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite)
        {
            throw new ArgumentException("The stream cannot be written to.", nameof(stream));
        }
    }

    /// <summary>Refuses colors with which the code would not be seen.</summary>
    /// <exception cref="ArgumentException">
    /// The foreground is transparent, is the background, or has the red, green and blue of an opaque background.
    /// </exception>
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
