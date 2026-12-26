namespace Brine2D.Rendering;

/// <summary>
/// How a fixed-resolution game image is scaled to fit the window.
/// </summary>
public enum ViewportScaleMode
{
    /// <summary>
    /// Scales uniformly to the largest size that fits entirely inside the window, centered, with
    /// letterbox or pillarbox bars filling the rest. Nothing is cropped or distorted.
    /// </summary>
    Fit,

    /// <summary>
    /// Scales by the largest whole-number multiple that fits inside the window, centered, with bars
    /// filling the rest. Every game pixel becomes the same number of screen pixels, which keeps
    /// pixel art sharp. Falls back to <see cref="Fit"/> while the window is smaller than the design
    /// resolution.
    /// </summary>
    IntegerFit,

    /// <summary>
    /// Stretches the image to fill the whole window. There are no bars, but the picture is distorted
    /// whenever the window and design aspect ratios differ.
    /// </summary>
    Stretch,

    /// <summary>
    /// Scales uniformly so the image covers the whole window, centered, cropping whatever overflows.
    /// There are no bars and no distortion, but the edges of the design resolution can be cut off.
    /// </summary>
    Fill
}
