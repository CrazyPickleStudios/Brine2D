using Brine2D.Core;
using Brine2D.Rendering;
using Brine2D.Rendering.Text;

namespace Brine2D.UI;

/// <summary>
/// Fluent, chainable configuration helpers for leaf UI components (<see cref="UIImage"/>,
/// <see cref="UILabel"/>, <see cref="UIProgressBar"/>) commonly composed together when
/// building HUD-style elements such as stat bars.
/// </summary>
public static class UILeafFluentExtensions
{
    /// <summary>
    /// Sets <see cref="UIImage.Tint"/> and returns <paramref name="image"/> for chaining.
    /// </summary>
    public static UIImage WithTint(this UIImage image, Color tint)
    {
        image.Tint = tint;
        return image;
    }

    /// <summary>
    /// Sets <see cref="UIImage.Alpha"/> and returns <paramref name="image"/> for chaining.
    /// </summary>
    public static UIImage WithAlpha(this UIImage image, float alpha)
    {
        image.Alpha = alpha;
        return image;
    }

    /// <summary>
    /// Sets <see cref="UIImage.SourceRect"/> and returns <paramref name="image"/> for chaining.
    /// </summary>
    public static UIImage WithSourceRect(this UIImage image, Rectangle? sourceRect)
    {
        image.SourceRect = sourceRect;
        return image;
    }

    /// <summary>
    /// Sets <see cref="UIImage.MaintainAspectRatio"/> and returns <paramref name="image"/> for chaining.
    /// </summary>
    public static UIImage MaintainAspect(this UIImage image, bool maintainAspectRatio = true)
    {
        image.MaintainAspectRatio = maintainAspectRatio;
        return image;
    }

    /// <summary>
    /// Sets <see cref="UIImage.Rotation"/> (radians) and returns <paramref name="image"/> for chaining.
    /// </summary>
    public static UIImage WithRotation(this UIImage image, float rotationRadians)
    {
        image.Rotation = rotationRadians;
        return image;
    }

    /// <summary>
    /// Sets <see cref="UILabel.Color"/> and returns <paramref name="label"/> for chaining.
    /// </summary>
    public static UILabel WithColor(this UILabel label, Color color)
    {
        label.Color = color;
        return label;
    }

    /// <summary>
    /// Sets <see cref="UILabel.Font"/> and returns <paramref name="label"/> for chaining.
    /// </summary>
    public static UILabel WithFont(this UILabel label, IFont? font)
    {
        label.Font = font;
        return label;
    }

    /// <summary>
    /// Sets <see cref="UILabel.MaxWidth"/> and returns <paramref name="label"/> for chaining.
    /// </summary>
    public static UILabel WithMaxWidth(this UILabel label, float maxWidth)
    {
        label.MaxWidth = maxWidth;
        return label;
    }

    /// <summary>
    /// Sets <see cref="UIProgressBar.FillColor"/> and <see cref="UIProgressBar.BackgroundColor"/>
    /// and returns <paramref name="progressBar"/> for chaining.
    /// </summary>
    public static UIProgressBar WithColors(this UIProgressBar progressBar, Color fillColor, Color? backgroundColor = null)
    {
        progressBar.FillColor = fillColor;
        if (backgroundColor.HasValue)
            progressBar.BackgroundColor = backgroundColor.Value;
        return progressBar;
    }

    /// <summary>
    /// Sets <see cref="UIProgressBar.MinValue"/>/<see cref="UIProgressBar.MaxValue"/> and
    /// returns <paramref name="progressBar"/> for chaining.
    /// </summary>
    public static UIProgressBar WithRange(this UIProgressBar progressBar, float minValue, float maxValue)
    {
        progressBar.MinValue = minValue;
        progressBar.MaxValue = maxValue;
        return progressBar;
    }

    /// <summary>
    /// Sets <see cref="UIProgressBar.Direction"/> and returns <paramref name="progressBar"/> for chaining.
    /// </summary>
    public static UIProgressBar WithDirection(this UIProgressBar progressBar, ProgressBarDirection direction)
    {
        progressBar.Direction = direction;
        return progressBar;
    }

    /// <summary>
    /// Sets <see cref="UIProgressBar.Label"/>/<see cref="UIProgressBar.LabelColor"/> and
    /// returns <paramref name="progressBar"/> for chaining.
    /// </summary>
    public static UIProgressBar WithLabel(this UIProgressBar progressBar, string label, Color? labelColor = null)
    {
        progressBar.Label = label;
        if (labelColor.HasValue)
            progressBar.LabelColor = labelColor.Value;
        return progressBar;
    }
}
