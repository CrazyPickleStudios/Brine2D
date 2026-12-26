using Brine2D.Core;
using Brine2D.Rendering;
using Microsoft.Extensions.Logging;

namespace Brine2D.Rendering.SDL.PostProcessing.Effects;

/// <summary>
/// Post-processing effect that scales the fixed-design-resolution main render target
/// into a centered, aspect-preserving rect within the current swapchain, filling the
/// remaining letterbox/pillarbox bars with <see cref="BarColor"/>.
/// </summary>
/// <remarks>
/// Unlike other <see cref="ISDL3PostProcessEffect"/> implementations, this effect's
/// "dimensions" (via <see cref="SetDimensions"/>) represent the live swapchain size,
/// not its own render size — the design resolution is fixed at construction and never
/// changes. The post-processing pipeline treats this effect as the presentation step rather than
/// a scene effect: it is excluded from the effect chain and applied last, after overlay content
/// (<c>OnRenderOverlay</c>) has been drawn onto the post-processed design-resolution image.
/// </remarks>
public sealed class LetterboxEffect : ISDL3PostProcessEffect
{
    private readonly ILogger<LetterboxEffect>? _logger;
    private readonly int _designWidth;
    private readonly int _designHeight;
    private readonly IViewport? _viewport;
    private int _swapchainWidth;
    private int _swapchainHeight;

    public int Order { get; set; } = int.MaxValue;
    public string Name => "Letterbox";
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Color used to fill the letterbox/pillarbox bars. Defaults to opaque black.
    /// </summary>
    public Color BarColor { get; set; } = new(0, 0, 0, 255);

    /// <summary>
    /// Scale mode used when no <see cref="IViewport"/> was supplied. Defaults to <see cref="ViewportScaleMode.Fit"/>.
    /// </summary>
    public ViewportScaleMode ScaleMode { get; set; } = ViewportScaleMode.Fit;

    /// <summary>
    /// Scale filter used when no <see cref="IViewport"/> was supplied. Defaults to <see cref="ViewportScaleFilter.Linear"/>.
    /// </summary>
    public ViewportScaleFilter ScaleFilter { get; set; } = ViewportScaleFilter.Linear;

    public LetterboxEffect(
        int designWidth,
        int designHeight,
        ILogger<LetterboxEffect>? logger = null,
        IViewport? viewport = null)
    {
        if (designWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(designWidth), "Design width must be positive");
        if (designHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(designHeight), "Design height must be positive");

        _designWidth = designWidth;
        _designHeight = designHeight;
        _swapchainWidth = designWidth;
        _swapchainHeight = designHeight;
        _logger = logger;
        _viewport = viewport;
    }

    /// <summary>
    /// Updates the tracked swapchain (window) dimensions. Called on window resize.
    /// </summary>
    public void SetDimensions(int width, int height)
    {
        _swapchainWidth = width;
        _swapchainHeight = height;
    }

    /// <summary>
    /// Computes the centered, aspect-preserving destination rect for the design
    /// resolution within the given swapchain dimensions.
    /// </summary>
    public (int X, int Y, int Width, int Height) ComputeFitRect(int swapchainWidth, int swapchainHeight)
    {
        var destination = ViewportLayout.Compute(
            _designWidth, _designHeight, swapchainWidth, swapchainHeight, ViewportScaleMode.Fit).Destination;

        return ((int)destination.X, (int)destination.Y, (int)destination.Width, (int)destination.Height);
    }

    /// <summary>
    /// Computes the full source/destination layout for the given swapchain dimensions using the
    /// active scale mode.
    /// </summary>
    public ViewportLayout ComputeLayout(int swapchainWidth, int swapchainHeight)
    {
        return ViewportLayout.Compute(
            _designWidth, _designHeight, swapchainWidth, swapchainHeight, _viewport?.ScaleMode ?? ScaleMode);
    }

    public void Apply(IRenderer renderer, nint sourceTexture, nint targetTexture, nint commandBuffer)
    {
        var layout = ComputeLayout(_swapchainWidth, _swapchainHeight);
        var source = layout.Source;
        var destination = layout.Destination;
        var filter = (_viewport?.ScaleFilter ?? ScaleFilter) == ViewportScaleFilter.Nearest
            ? SDL3.SDL.GPUFilter.Nearest
            : SDL3.SDL.GPUFilter.Linear;

        _logger?.LogDebug(
            "LetterboxEffect: Fitting {DesignWidth}x{DesignHeight} into {SwapchainWidth}x{SwapchainHeight} -> rect ({X}, {Y}, {Width}, {Height})",
            _designWidth, _designHeight, _swapchainWidth, _swapchainHeight,
            destination.X, destination.Y, destination.Width, destination.Height);

        var coversOutput = destination.X <= 0 && destination.Y <= 0 &&
                           destination.Width >= _swapchainWidth && destination.Height >= _swapchainHeight;

        if (!coversOutput)
            FullScreenQuad.Clear(commandBuffer, targetTexture, _swapchainWidth, _swapchainHeight, BarColor, _logger);

        FullScreenQuad.Blit(
            commandBuffer,
            sourceTexture,
            targetTexture,
            sourceX: (int)source.X,
            sourceY: (int)source.Y,
            sourceWidth: (int)source.Width,
            sourceHeight: (int)source.Height,
            destX: (int)destination.X,
            destY: (int)destination.Y,
            destWidth: (int)destination.Width,
            destHeight: (int)destination.Height,
            logger: _logger,
            filter: filter);
    }
}
