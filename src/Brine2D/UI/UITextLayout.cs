using System.Numerics;
using Brine2D.Rendering;
using Brine2D.Rendering.Text;

namespace Brine2D.UI;

internal static class UITextLayout
{
    /// <summary>
    /// Returns the top of the text so it is vertically centred on <paramref name="centerY"/>. Single-line text
    /// is centred on its capital letters when <paramref name="centerOnCapHeight"/> is set and the font reports
    /// a capital height; anything else is centred on its line box.
    /// </summary>
    internal static float CenteredTop(
        IRenderer renderer,
        TextRenderOptions options,
        string text,
        Vector2 textSize,
        float centerY,
        bool centerOnCapHeight)
    {
        if (centerOnCapHeight && !text.Contains('\n') && renderer.GetTextMetrics(options) is { } metrics &&
            metrics.CapCenteredTop(centerY) is { } top)
        {
            return top;
        }

        return centerY - textSize.Y / 2f;
    }

    /// <summary>
    /// Width of the block that text wraps and aligns within for a label in a fixed box: the box width, or
    /// <paramref name="maxWidth"/> when that is smaller. Zero when the box has no width.
    /// </summary>
    internal static float BlockWidth(float maxWidth, float boxWidth)
        => maxWidth > 0f ? MathF.Min(maxWidth, boxWidth) : boxWidth;

    /// <summary>
    /// Returns where to draw <paramref name="text"/> so it sits in a box at <paramref name="position"/> with
    /// the given alignment. <paramref name="options"/> must already wrap at <paramref name="blockWidth"/> and
    /// align lines within it.
    /// </summary>
    internal static Vector2 PlaceInBox(
        IRenderer renderer,
        TextRenderOptions options,
        string text,
        Vector2 position,
        Vector2 box,
        float blockWidth,
        TextAlignment horizontal,
        VerticalAlignment vertical,
        bool centerOnCapHeight)
    {
        var textSize = renderer.MeasureText(text, options);

        if (blockWidth <= 0f)
            blockWidth = textSize.X;

        float x = position.X + horizontal switch
        {
            TextAlignment.Center => (box.X - blockWidth) / 2f,
            TextAlignment.Right => box.X - blockWidth,
            _ => 0f
        };

        float y = vertical switch
        {
            VerticalAlignment.Middle => CenteredTop(renderer, options, text, textSize, position.Y + box.Y / 2f, centerOnCapHeight),
            VerticalAlignment.Bottom => position.Y + box.Y - textSize.Y,
            _ => position.Y
        };

        return new Vector2(MathF.Round(x), MathF.Round(y));
    }
}
