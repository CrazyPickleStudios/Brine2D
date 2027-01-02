using System.ComponentModel.DataAnnotations;
using System.Drawing;

namespace Brine2D.Rendering;

/// <summary>
/// Configuration options for the rendering system.
/// </summary>
public sealed class RenderingOptions
{
    /// <summary>
    /// Synchronizes frame rate with the display refresh rate. Default: <see langword="true"/>.
    /// When disabled, use <see cref="TargetFPS"/> to cap the frame rate manually.
    /// </summary>
    public bool VSync { get; set; } = true;

    /// <summary>
    /// Preferred GPU driver backend.
    /// If null or Auto, SDL3 will automatically select the best driver for the platform.
    /// </summary>
    public GPUDriver PreferredGPUDriver { get; set; } = GPUDriver.Auto;

    /// <summary>
    /// Gets or sets the target frames per second for the game loop.
    /// 0 = unlimited (use VSync or monitor refresh rate).
    /// </summary>
    [Range(0, 240, ErrorMessage = "TargetFPS must be between 0 (uncapped) and 240")]
    public int TargetFPS { get; set; } = 0;

    /// <summary>
    /// Gets or sets the maximum delta time in milliseconds applied per frame.
    /// Prevents runaway physics or update logic after a pause, debugger break, or frame spike.
    /// Default: 100ms. Set higher for games with heavy simulation; lower for tighter physics.
    /// </summary>
    [Range(1, 1000, ErrorMessage = "MaxDeltaTimeMs must be between 1 and 1000.")]
    public int MaxDeltaTimeMs { get; set; } = 100;

    /// <summary>
    /// Gets or sets the number of vertices that can be staged per GPU transfer pass.
    /// </summary>
    /// <remarks>
    /// This value sizes the GPU vertex buffer and per-frame transfer buffers (3 in flight).
    /// Each vertex is 32 bytes, so memory cost is approximately <c>MaxVerticesPerFrame × 32 × 4</c> bytes
    /// (1 vertex buffer + 3 transfer buffers). The default of 50,000 uses ~6.4 MB total.
    /// When this limit is reached mid-frame, the renderer automatically flushes pending draw calls
    /// to the GPU and reuses the buffer space — no vertices are dropped.
    /// Larger values reduce the number of mid-frame flush passes at the cost of more GPU memory.
    /// </remarks>
    [Range(1000, 1_000_000, ErrorMessage = "MaxVerticesPerFrame must be between 1,000 and 1,000,000")]
    public int MaxVerticesPerFrame { get; set; } = 50_000;

    /// <summary>
    /// Gets or sets the maximum number of particles that can be rendered per frame using
    /// hardware instancing. Each particle occupies one 48-byte instance record in the GPU buffer.
    /// Memory cost is approximately <c>MaxParticlesPerFrame × 48 × 4</c> bytes
    /// (1 instance buffer + 3 transfer buffers in-flight). The default of 20,000 uses ~3.8 MB total.
    /// Particles beyond this limit per emitter flush are silently dropped for that frame.
    /// </summary>
    [Range(100, 1_000_000, ErrorMessage = "MaxParticlesPerFrame must be between 100 and 1,000,000")]
    public int MaxParticlesPerFrame { get; set; } = 20_000;

    /// <summary>
    /// Snaps sprite/primitive vertex positions to whole pixel coordinates before submitting to the GPU.
    /// Eliminates sub-pixel jitter on pixel-art games. Default: <see langword="true"/>.
    /// Disable for smooth sub-pixel movement (e.g., physics-driven objects at high resolution).
    /// </summary>
    public bool PixelSnapping { get; set; } = true;

    /// <summary>
    /// Reserved for future MSAA support. Currently only <c>1</c> (no MSAA) is supported;
    /// values greater than 1 are logged as a warning and ignored.
    /// </summary>
    [Range(1, 8, ErrorMessage = "MsaaSamples must be 1 (no MSAA) or a power of two up to 8")]
    public int MsaaSamples { get; set; } = 1;

    /// <summary>
    /// Paths to font files used for characters the default font cannot draw (for example CJK).
    /// Fonts are tried in order, before any system fallback fonts, and are loaded at the default font's size.
    /// Use this to bundle a font with your game, or to choose a regional CJK variant: the same Han
    /// character looks different in Chinese, Japanese and Korean fonts, so the first font listed
    /// that contains a character decides its shape. Missing files are skipped with a warning.
    /// </summary>
    public List<string> FallbackFontPaths { get; set; } = [];

    /// <summary>
    /// Appends fonts installed on the operating system (CJK, symbols, emoji) after
    /// <see cref="FallbackFontPaths"/>, so text in other languages renders without bundling a font.
    /// Default: <see langword="true"/>. Disable for fully reproducible output across machines.
    /// </summary>
    public bool UseSystemFallbackFonts { get; set; } = true;

    /// <summary>
    /// BCP 47 language tag of the text your game shows, for example <c>"ja"</c>, <c>"ko"</c>,
    /// <c>"zh-Hans"</c> or <c>"zh-Hant"</c>. Chinese, Japanese and Korean share Han characters that are
    /// drawn differently in each language, so this picks the matching system font first and tells the
    /// shaper which language rules to use. Leave <see langword="null"/> for the default order.
    /// Has no effect on fonts listed in <see cref="FallbackFontPaths"/>, which always come first.
    /// </summary>
    public string? Language { get; set; }

    /// <summary>
    /// Draws the input method's in-progress composition text (the underlined text typed before a
    /// Chinese, Japanese or Korean character is confirmed) inside <see cref="UI.UITextInput"/> and
    /// <see cref="UI.UITextArea"/> instead of in a separate operating system window. This also works
    /// in exclusive fullscreen, where native IME windows can be hidden. The candidate list is still drawn
    /// by the operating system. Applied when SDL starts, so changes after startup are ignored.
    /// Disable it if your game has custom text fields that do not draw
    /// <see cref="Input.IInputContext.ImeComposition"/>. Default: <see langword="true"/>.
    /// </summary>
    public bool InlineImeComposition { get; set; } = true;

    public Color ClearColor { get; set; } = Color.FromArgb(255, 52, 78, 65);

    // Mirrors the attributes above without reflection, so it works in trimmed and AOT builds.
    internal void Validate(ICollection<string> errors)
    {
        if (TargetFPS is < 0 or > 240)
            errors.Add("TargetFPS must be between 0 (uncapped) and 240");
        if (MaxDeltaTimeMs is < 1 or > 1000)
            errors.Add("MaxDeltaTimeMs must be between 1 and 1000.");
        if (MaxVerticesPerFrame is < 1000 or > 1_000_000)
            errors.Add("MaxVerticesPerFrame must be between 1,000 and 1,000,000");
        if (MaxParticlesPerFrame is < 100 or > 1_000_000)
            errors.Add("MaxParticlesPerFrame must be between 100 and 1,000,000");
        if (MsaaSamples is < 1 or > 8)
            errors.Add("MsaaSamples must be 1 (no MSAA) or a power of two up to 8");
    }
}