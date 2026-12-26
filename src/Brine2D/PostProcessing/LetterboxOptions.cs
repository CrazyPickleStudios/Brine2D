using Brine2D.Core;

namespace Brine2D.Rendering.SDL.PostProcessing;

/// <summary>
/// Configuration for a fixed design resolution registered with
/// <see cref="PostProcessingServiceCollectionExtensions.AddLetterbox(Microsoft.Extensions.DependencyInjection.IServiceCollection, int, int, System.Action{LetterboxOptions})"/>.
/// </summary>
public sealed class LetterboxOptions
{
    /// <summary>
    /// Gets or sets the color used to fill the bars outside the game area. Defaults to opaque black.
    /// </summary>
    public Color BarColor { get; set; } = new(0, 0, 0, 255);

    /// <summary>
    /// Gets or sets how the design resolution is scaled into the window. Defaults to <see cref="ViewportScaleMode.Fit"/>.
    /// </summary>
    public ViewportScaleMode ScaleMode { get; set; } = ViewportScaleMode.Fit;

    /// <summary>
    /// Gets or sets the texture filter used when scaling. Defaults to <see cref="ViewportScaleFilter.Linear"/>.
    /// Use <see cref="ViewportScaleFilter.Nearest"/> for pixel art.
    /// </summary>
    public ViewportScaleFilter ScaleFilter { get; set; } = ViewportScaleFilter.Linear;
}
