using Brine2D.Assets;
using Brine2D.Rendering.Text;
using Microsoft.Extensions.Logging;
using System.Numerics;

namespace Brine2D.Rendering;

/// <summary>
/// Owns the default font, its fallback chain, markup parsing, and text measurement.
/// Layout and shaping are delegated to <see cref="TextLayout"/> and <see cref="ShapedTextCache"/>.
/// </summary>
internal sealed class SDL3TextRenderer : ITextMeasurer, IDisposable
{
    private static readonly PlainTextParser _plainTextParser = new();

    private readonly ILogger<SDL3TextRenderer> _logger;
    private readonly IFontLoader? _fontLoader;
    private readonly RenderingOptions? _renderingOptions;
    private readonly AssetOptions? _assetOptions;
    private readonly IMarkupParser _defaultMarkupParser;
    private readonly List<IFont> _fallbackFonts = new();
    private readonly List<IFont> _ownedVariantFonts = new();
    private readonly ShapedTextCache _shaper;
    private readonly TextLayoutScratch _drawScratch = new();
    private readonly TextLayoutScratch _measureScratch = new();
    private readonly TextRun[] _singleRun = new TextRun[1];

    private IFont? _defaultFont;
    private bool _ownsDefaultFont;
    private bool _disposed;

    public SDL3TextRenderer(
        ILogger<SDL3TextRenderer> logger,
        ILoggerFactory loggerFactory,
        IFontLoader? fontLoader,
        RenderingOptions? renderingOptions = null,
        AssetOptions? assetOptions = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ArgumentNullException.ThrowIfNull(loggerFactory);
        _fontLoader = fontLoader;
        _renderingOptions = renderingOptions;
        _assetOptions = assetOptions;

        _defaultMarkupParser = new BBCodeParser(_logger);
        _shaper = new ShapedTextCache(_logger);
        _shaper.SetLanguage(renderingOptions?.Language);
    }

    public IFont? DefaultFont => _defaultFont;

    public ShapedTextCache Shaper => _shaper;

    public void AttachDevice(nint device) => _shaper.AttachDevice(device);

    public void BeginFrame() => _shaper.BeginFrame();

    public async Task LoadDefaultFontAsync(CancellationToken cancellationToken = default)
    {
        if (_fontLoader == null)
        {
            _logger.LogInformation("No font loader available, text rendering will require SetDefaultFont()");
            return;
        }

        try
        {
            var tempPath = await ExtractEmbeddedFontAsync("NotoSans-Regular.ttf", cancellationToken);
            if (tempPath == null)
            {
                _logger.LogWarning("Default font not found in embedded resources");
                return;
            }

            _logger.LogDebug("Font extracted to: {TempPath}", tempPath);

            var loadedFont = await _fontLoader.LoadFontAsync(tempPath, 16, cancellationToken);

            DisposeOwnedFont();
            _defaultFont = loadedFont;
            _ownsDefaultFont = true;
            await LoadEmbeddedVariantsAsync(loadedFont, cancellationToken);
            AttachFallbackFonts(loadedFont);
            _logger.LogInformation("Default font loaded from embedded resource at 16pt");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load default font");
        }
    }

    public void SetDefaultFont(IFont? font)
    {
        DisposeOwnedFont();

        _defaultFont = font;
        _ownsDefaultFont = false;

        if (font != null)
            AttachFallbackFonts(font);

        if (_defaultFont != null)
        {
            if (_defaultFont is not SDL3Font)
            {
                _logger.LogWarning(
                    "Font {Font} is not an SDL3Font; text measurement and rendering will not function",
                    _defaultFont.Name);
            }

            _logger.LogInformation("Default font set to {Font}", _defaultFont.Name);
        }
    }

    public IReadOnlyList<TextRun> ParseText(string text, TextRenderOptions options)
    {
        var parser = options.ParseMarkup
            ? (options.MarkupParser ?? _defaultMarkupParser)
            : _plainTextParser;

        return parser.Parse(text, options);
    }

    public IReadOnlyList<TextRun> CreateRuns(string text, TextRenderOptions options)
    {
        IReadOnlyList<TextRun> runs = options.ParseMarkup
            ? ParseText(text, options)
            : new[]
            {
                new TextRun { Text = text, Color = options.Color, FontSize = options.FontSize }
            };

        return options.Font == null ? runs : ApplyFont(runs, options.Font);
    }

    public List<LayoutLine> Layout(IReadOnlyList<TextRun> runs, float? maxWidth, float lineSpacing)
        => TextLayout.Build(runs, maxWidth, lineSpacing, this);

    /// <summary>
    /// Like <see cref="CreateRuns"/>, but plain text reuses one shared run array. The result is valid only
    /// until the next call and must be consumed immediately.
    /// </summary>
    public IReadOnlyList<TextRun> CreateTransientRuns(string text, TextRenderOptions options)
    {
        if (options.ParseMarkup)
            return CreateRuns(text, options);

        _singleRun[0] = new TextRun { Text = text, Color = options.Color, FontSize = options.FontSize, Font = options.Font };
        return _singleRun;
    }

    /// <summary>
    /// Lays out text for drawing without allocating. The lines are valid only until the next call.
    /// </summary>
    public List<LayoutLine> LayoutForDraw(IReadOnlyList<TextRun> runs, float? maxWidth, float lineSpacing)
        => TextLayout.Build(runs, maxWidth, lineSpacing, this, _drawScratch);

    private List<LayoutLine> LayoutForMeasure(IReadOnlyList<TextRun> runs, float? maxWidth, float lineSpacing)
        => TextLayout.Build(runs, maxWidth, lineSpacing, this, _measureScratch);

    public FontStack? GetStack(in TextRun run)
    {
        var font = run.Font as SDL3Font ?? _defaultFont as SDL3Font;
        return font == null ? null : _shaper.GetStack(font.Handle, run.FontSize ?? font.Size, run.Style, font.Variants);
    }

    public FontStack? GetStack(in TextRun run, float rasterScale)
    {
        var font = run.Font as SDL3Font ?? _defaultFont as SDL3Font;
        return font == null
            ? null
            : _shaper.GetStack(font.Handle, (run.FontSize ?? font.Size) * rasterScale, run.Style, font.Variants);
    }

    public float MeasureWidth(ReadOnlySpan<char> text, in TextRun run)
        => GetStack(run)?.MeasureWidth(text) ?? 0f;

    public float GetHeight(in TextRun run) => GetStack(run)?.Height ?? 0f;

    public float GetAscent(in TextRun run) => GetStack(run)?.Ascent ?? 0f;

    public TextMetrics? GetTextMetrics(TextRenderOptions options)
    {
        var run = new TextRun { Text = string.Empty, FontSize = options.FontSize, Font = options.Font };
        var stack = GetStack(run);
        return stack == null ? null : new TextMetrics(stack.Ascent, stack.CapHeight, stack.Height);
    }

    public Vector2 MeasureText(string text, float? fontSize = null, float lineSpacing = 1.2f)
    {
        if (string.IsNullOrEmpty(text) || _defaultFont == null)
            return Vector2.Zero;

        _singleRun[0] = new TextRun { Text = text, FontSize = fontSize ?? _defaultFont.Size };
        var lines = LayoutForMeasure(_singleRun, null, lineSpacing);
        return new Vector2(TextLayout.WidestLine(lines), TextLayout.TotalHeight(lines));
    }

    public Vector2 MeasureTextWithOptions(string text, TextRenderOptions options)
    {
        if (string.IsNullOrEmpty(text) || _defaultFont == null)
            return Vector2.Zero;

        var lines = LayoutForMeasure(CreateTransientRuns(text, options), options.MaxWidth, options.LineSpacing);
        float width = options.MaxWidth ?? TextLayout.WidestLine(lines);
        return new Vector2(width, TextLayout.TotalHeight(lines));
    }

    public Vector2 MeasureTextRuns(IReadOnlyList<TextRun> runs, float lineSpacing = 1.2f)
    {
        var lines = LayoutForMeasure(runs, null, lineSpacing);
        return new Vector2(TextLayout.WidestLine(lines), TextLayout.TotalHeight(lines));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _shaper.Dispose();
        DisposeOwnedFont();
    }

    private static IReadOnlyList<TextRun> ApplyFont(IReadOnlyList<TextRun> runs, IFont font)
    {
        var result = new TextRun[runs.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = runs[i].Font == null ? runs[i] with { Font = font } : runs[i];

        return result;
    }

    private void DisposeOwnedFont()
    {
        DisposeFallbackFonts();
        DisposeOwnedVariantFonts();

        if (_ownsDefaultFont)
            _defaultFont?.Dispose();

        _defaultFont = null;
        _ownsDefaultFont = false;
    }

    private async Task<string?> ExtractEmbeddedFontAsync(string fileName, CancellationToken cancellationToken)
    {
        var assembly = typeof(SDL3Renderer).Assembly;

        using var stream = assembly.GetManifestResourceStream("Brine2D.SDL.Fonts." + fileName);
        if (stream == null)
            return null;

        var tempPath = Path.Combine(Path.GetTempPath(), "Brine2D", fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(tempPath)!);

        // An earlier renderer or process may still hold the extracted file open, so reuse it when it is intact.
        if (!File.Exists(tempPath) || new FileInfo(tempPath).Length != stream.Length)
        {
            using var fileStream = File.Create(tempPath);
            await stream.CopyToAsync(fileStream, cancellationToken);
        }

        return tempPath;
    }

    private async Task LoadEmbeddedVariantsAsync(IFont regular, CancellationToken cancellationToken)
    {
        if (regular is not SDL3Font sdlRegular || _fontLoader == null)
            return;

        var bold = await LoadEmbeddedVariantAsync("NotoSans-Bold.ttf", regular.Size, cancellationToken);
        var italic = await LoadEmbeddedVariantAsync("NotoSans-Italic.ttf", regular.Size, cancellationToken);
        var boldItalic = await LoadEmbeddedVariantAsync("NotoSans-BoldItalic.ttf", regular.Size, cancellationToken);

        sdlRegular.SetStyleVariants(bold, italic, boldItalic);
    }

    private async Task<SDL3Font?> LoadEmbeddedVariantAsync(string fileName, int size, CancellationToken cancellationToken)
    {
        try
        {
            var path = await ExtractEmbeddedFontAsync(fileName, cancellationToken);
            if (path == null)
            {
                _logger.LogWarning("Embedded font {File} not found; the style will be synthesized", fileName);
                return null;
            }

            var font = await _fontLoader!.LoadFontAsync(path, size, cancellationToken);
            if (font is not SDL3Font { IsLoaded: true } sdlFont)
            {
                _fontLoader.UnloadFont(font);
                return null;
            }

            _ownedVariantFonts.Add(font);
            return sdlFont;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load embedded font {File}; the style will be synthesized", fileName);
            return null;
        }
    }

    private void DisposeOwnedVariantFonts()
    {
        if (_ownedVariantFonts.Count == 0)
            return;

        if (_ownsDefaultFont && _defaultFont is SDL3Font sdlDefault)
            sdlDefault.SetStyleVariants(null);

        _shaper.RetireAll();

        foreach (var variant in _ownedVariantFonts)
        {
            if (_fontLoader != null)
                _fontLoader.UnloadFont(variant);
            else
                variant.Dispose();
        }

        _ownedVariantFonts.Clear();
    }

    private void AttachFallbackFonts(IFont primary)
    {
        DisposeFallbackFonts();

        if (_fontLoader == null || _renderingOptions == null || primary is not SDL3Font { IsLoaded: true } sdlPrimary)
            return;

        var paths = new List<string>();

        foreach (var path in _renderingOptions.FallbackFontPaths)
        {
            var resolved = AssetPaths.Resolve(path, _assetOptions);
            if (File.Exists(resolved))
                paths.Add(resolved);
            else
                _logger.LogWarning("Fallback font not found: {Path}", path);
        }

        if (_renderingOptions.UseSystemFallbackFonts)
            paths.AddRange(SystemFontFallbacks.Resolve(_renderingOptions.Language));

        var handles = new List<nint>();

        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var fallback = _fontLoader.LoadFont(path, sdlPrimary.Size);
                if (fallback is SDL3Font { IsLoaded: true } sdlFallback)
                {
                    _fallbackFonts.Add(fallback);
                    handles.Add(sdlFallback.Handle);
                    continue;
                }

                _fontLoader.UnloadFont(fallback);
                _logger.LogWarning("Could not use fallback font {Path}", path);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load fallback font {Path}", path);
            }
        }

        _shaper.SetFallbackTemplates(handles);
        _logger.LogInformation("{Count} fallback font(s) attached to {Font}", _fallbackFonts.Count, primary.Name);
    }

    private void DisposeFallbackFonts()
    {
        _shaper.SetFallbackTemplates(Array.Empty<nint>());

        foreach (var fallback in _fallbackFonts)
        {
            if (_fontLoader != null)
                _fontLoader.UnloadFont(fallback);
            else
                fallback.Dispose();
        }

        _fallbackFonts.Clear();
    }
}
