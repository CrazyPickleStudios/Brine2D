using System.Numerics;
using Brine2D.Core;

namespace Brine2D.Rendering;

/// <summary>
/// Describes how a fixed-resolution game image (the design resolution) is placed inside the window
/// output, and converts positions between the two spaces.
/// </summary>
/// <param name="DesignWidth">Width of the fixed game resolution.</param>
/// <param name="DesignHeight">Height of the fixed game resolution.</param>
/// <param name="OutputWidth">Width of the window output in pixels.</param>
/// <param name="OutputHeight">Height of the window output in pixels.</param>
/// <param name="ScaleMode">The scale mode this layout was computed for.</param>
/// <param name="Source">The part of the design resolution that is visible. The whole design resolution except for <see cref="ViewportScaleMode.Fill"/>, which crops it.</param>
/// <param name="Destination">The rectangle of the window output the visible part is drawn into. Anything outside it is a letterbox or pillarbox bar.</param>
public readonly record struct ViewportLayout(
    int DesignWidth,
    int DesignHeight,
    int OutputWidth,
    int OutputHeight,
    ViewportScaleMode ScaleMode,
    Rectangle Source,
    Rectangle Destination)
{
    /// <summary>
    /// Gets whether the window output has a usable size. A layout computed for a zero-sized output
    /// (for example a minimized window) is not valid and converts positions unchanged.
    /// </summary>
    public bool IsValid =>
        Source.Width > 0 && Source.Height > 0 && Destination.Width > 0 && Destination.Height > 0;

    /// <summary>
    /// Gets how many output pixels one design pixel covers on each axis.
    /// </summary>
    public Vector2 Scale => IsValid
        ? new Vector2(Destination.Width / Source.Width, Destination.Height / Source.Height)
        : Vector2.One;

    /// <summary>
    /// Gets the part of the design coordinate space that the whole window output covers, including the
    /// letterbox and pillarbox bars. It is larger than the design resolution when bars are shown, and
    /// smaller when <see cref="ViewportScaleMode.Fill"/> crops it. Use it to anchor user interface to the
    /// window edges instead of the game image.
    /// </summary>
    public Rectangle VisibleDesignBounds
    {
        get
        {
            if (!IsValid)
                return new Rectangle(0, 0, DesignWidth, DesignHeight);

            var topLeft = OutputToDesign(Vector2.Zero);
            var bottomRight = OutputToDesign(new Vector2(OutputWidth, OutputHeight));
            return new Rectangle(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        }
    }

    /// <summary>
    /// Computes the layout of a <paramref name="designWidth"/> x <paramref name="designHeight"/>
    /// image inside a <paramref name="outputWidth"/> x <paramref name="outputHeight"/> output.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The design resolution is not positive.</exception>
    public static ViewportLayout Compute(
        int designWidth,
        int designHeight,
        int outputWidth,
        int outputHeight,
        ViewportScaleMode scaleMode)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(designWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(designHeight);

        var fullSource = new Rectangle(0, 0, designWidth, designHeight);

        if (outputWidth <= 0 || outputHeight <= 0)
        {
            return new ViewportLayout(
                designWidth, designHeight, Math.Max(outputWidth, 0), Math.Max(outputHeight, 0),
                scaleMode, fullSource, default);
        }

        var source = fullSource;
        (int X, int Y, int Width, int Height) destination;

        switch (scaleMode)
        {
            case ViewportScaleMode.Stretch:
                destination = (0, 0, outputWidth, outputHeight);
                break;

            case ViewportScaleMode.IntegerFit:
                int multiple = Math.Min(outputWidth / designWidth, outputHeight / designHeight);
                destination = multiple >= 1
                    ? Center(designWidth * multiple, designHeight * multiple, outputWidth, outputHeight)
                    : ComputeFit(designWidth, designHeight, outputWidth, outputHeight);
                break;

            case ViewportScaleMode.Fill:
                source = ComputeFillSource(designWidth, designHeight, outputWidth, outputHeight);
                destination = (0, 0, outputWidth, outputHeight);
                break;

            default:
                destination = ComputeFit(designWidth, designHeight, outputWidth, outputHeight);
                break;
        }

        return new ViewportLayout(
            designWidth, designHeight, outputWidth, outputHeight, scaleMode, source,
            new Rectangle(destination.X, destination.Y, destination.Width, destination.Height));
    }

    /// <summary>
    /// Converts a position in window output pixels to design resolution coordinates. The result lies
    /// outside the design resolution when the position is over a letterbox or pillarbox bar.
    /// </summary>
    public Vector2 OutputToDesign(Vector2 output)
    {
        if (!IsValid)
            return output;

        return new Vector2(
            Source.X + (output.X - Destination.X) * Source.Width / Destination.Width,
            Source.Y + (output.Y - Destination.Y) * Source.Height / Destination.Height);
    }

    /// <summary>
    /// Converts a position in design resolution coordinates to window output pixels.
    /// </summary>
    public Vector2 DesignToOutput(Vector2 design)
    {
        if (!IsValid)
            return design;

        return new Vector2(
            Destination.X + (design.X - Source.X) * Destination.Width / Source.Width,
            Destination.Y + (design.Y - Source.Y) * Destination.Height / Source.Height);
    }

    /// <summary>
    /// Converts a movement in window output pixels to a movement in design resolution units.
    /// </summary>
    public Vector2 OutputToDesignDelta(Vector2 output)
    {
        if (!IsValid)
            return output;

        return new Vector2(
            output.X * Source.Width / Destination.Width,
            output.Y * Source.Height / Destination.Height);
    }

    /// <summary>
    /// Returns whether a window output position is over the game image rather than a bar.
    /// </summary>
    public bool ContainsOutputPosition(Vector2 output) => IsValid && Destination.Contains(output);

    private static (int X, int Y, int Width, int Height) ComputeFit(
        int designWidth,
        int designHeight,
        int outputWidth,
        int outputHeight)
    {
        double designAspect = (double)designWidth / designHeight;
        double outputAspect = (double)outputWidth / outputHeight;

        int fitWidth, fitHeight;
        if (outputAspect > designAspect)
        {
            fitHeight = outputHeight;
            fitWidth = (int)Math.Round(fitHeight * designAspect);
        }
        else
        {
            fitWidth = outputWidth;
            fitHeight = (int)Math.Round(fitWidth / designAspect);
        }

        fitWidth = Math.Clamp(fitWidth, 1, outputWidth);
        fitHeight = Math.Clamp(fitHeight, 1, outputHeight);

        return Center(fitWidth, fitHeight, outputWidth, outputHeight);
    }

    private static (int X, int Y, int Width, int Height) Center(int width, int height, int outputWidth, int outputHeight) =>
        ((outputWidth - width) / 2, (outputHeight - height) / 2, width, height);

    private static Rectangle ComputeFillSource(int designWidth, int designHeight, int outputWidth, int outputHeight)
    {
        double designAspect = (double)designWidth / designHeight;
        double outputAspect = (double)outputWidth / outputHeight;

        int sourceWidth = designWidth;
        int sourceHeight = designHeight;

        if (outputAspect > designAspect)
            sourceHeight = Math.Clamp((int)Math.Round(designWidth / outputAspect), 1, designHeight);
        else
            sourceWidth = Math.Clamp((int)Math.Round(designHeight * outputAspect), 1, designWidth);

        return new Rectangle(
            (designWidth - sourceWidth) / 2,
            (designHeight - sourceHeight) / 2,
            sourceWidth,
            sourceHeight);
    }
}
