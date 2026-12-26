namespace Brine2D.Rendering;

/// <summary>
/// Texture filter used when a fixed-resolution game image is scaled to the window.
/// </summary>
public enum ViewportScaleFilter
{
    /// <summary>
    /// Smooth bilinear filtering. Best for high-resolution art and non-integer scales.
    /// </summary>
    Linear,

    /// <summary>
    /// Nearest-neighbor sampling. Keeps hard pixel edges; pair it with
    /// <see cref="ViewportScaleMode.IntegerFit"/> for pixel art.
    /// </summary>
    Nearest
}
