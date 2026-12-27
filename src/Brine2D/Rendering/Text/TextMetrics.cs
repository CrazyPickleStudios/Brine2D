namespace Brine2D.Rendering.Text;

/// <summary>
/// Vertical font measurements for one font at one size, in pixels.
/// </summary>
/// <param name="Ascent">Distance from the top of a line to the baseline.</param>
/// <param name="CapHeight">Height of a capital letter above the baseline. Zero when the font does not report one.</param>
/// <param name="LineHeight">Height of a single line at a line spacing of 1.</param>
public readonly record struct TextMetrics(float Ascent, float CapHeight, float LineHeight)
{
    /// <summary>
    /// Returns the top of a single line of text that places the middle of a capital letter at
    /// <paramref name="centerY"/>, or <c>null</c> when no capital height is available.
    /// </summary>
    /// <remarks>
    /// Centring the line box instead leaves text looking too high or too low in fonts whose ascent and
    /// descent are not symmetrical around the capitals.
    /// </remarks>
    public float? CapCenteredTop(float centerY)
        => CapHeight > 0f ? centerY - Ascent + CapHeight / 2f : null;
}
