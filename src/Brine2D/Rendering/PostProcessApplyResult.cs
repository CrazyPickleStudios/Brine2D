using Brine2D.Rendering.SDL.PostProcessing;

namespace Brine2D.Rendering;

/// <summary>
/// Outcome of running the scene post-processing chain for a frame.
/// </summary>
/// <param name="EffectsApplied">True when the chain produced output (in the swapchain or in <paramref name="IntermediateOutput"/>).</param>
/// <param name="IntermediateOutput">
/// The design-resolution target holding the result when a presenter is registered, so overlay
/// content can be drawn onto it before it is scaled to the swapchain; <see langword="null"/> when
/// the chain wrote directly to the swapchain.
/// </param>
internal readonly record struct PostProcessApplyResult(bool EffectsApplied, RenderTarget? IntermediateOutput);
