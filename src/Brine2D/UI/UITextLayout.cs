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
}
