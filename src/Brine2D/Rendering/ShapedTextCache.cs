using System.Numerics;
using Brine2D.Rendering.Text;
using Microsoft.Extensions.Logging;
using SDL3;

namespace Brine2D.Rendering;

/// <summary>
/// One glyph rectangle produced by the SDL_ttf text engine, relative to the text's top-left corner.
/// </summary>
internal readonly record struct GlyphQuad(
    nint Texture,
    bool IsColor,
    float X,
    float Y,
    float Width,
    float Height,
    float U1,
    float V1,
    float U2,
    float V2);

/// <summary>
/// Owns sized font stacks, measures text with full shaping, and turns shaped text into atlas quads using
/// SDL_ttf's GPU text engine. Fonts and texts that are no longer needed are released only at frame start,
/// because the atlas space of a destroyed text may be reused immediately.
/// </summary>
internal sealed unsafe class ShapedTextCache : IDisposable
{
    internal const int MaxStacks = 32;
    internal const int MaxTextAgeFrames = 180;
    internal const int MaxTextsPerStack = 2048;
    private const int SizeStepsPerPoint = 4;
    private const int ColorImageType = 2;
    private const int AlphaImageType = 1;

    private readonly ILogger _logger;
    private readonly Dictionary<StackKey, FontStack> _stacks = new();
    private readonly List<FontStack> _retired = new();
    private readonly List<nint> _fallbackTemplates = new();

    private nint _engine;
    private long _frame;
    private bool _disposed;

    public ShapedTextCache(ILogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool CanDraw => _engine != 0;

    public int StackCount => _stacks.Count;

    public int RetiredStackCount => _retired.Count;

    public long Frame => _frame;

    public string? Language { get; private set; }

    public void SetLanguage(string? language)
    {
        language = string.IsNullOrWhiteSpace(language) ? null : language.Trim();
        if (string.Equals(Language, language, StringComparison.Ordinal))
            return;

        Language = language;
        RetireAll();
    }

    public void AttachDevice(nint device)
    {
        if (_disposed || _engine != 0 || device == 0)
            return;

        _engine = TTF.CreateGPUTextEngine(device);
        if (_engine == 0)
            _logger.LogError("Could not create the SDL_ttf GPU text engine: {Error}", SDL3.SDL.GetError());
    }

    public void SetFallbackTemplates(IEnumerable<nint> fonts)
    {
        _fallbackTemplates.Clear();
        _fallbackTemplates.AddRange(fonts);
        RetireAll();
    }

    public void RetireAll()
    {
        _retired.AddRange(_stacks.Values);
        _stacks.Clear();
    }

    public FontStack? GetStack(nint primary, float fontSize, TextStyle style, FontVariants variants = default)
    {
        if (_disposed || primary == 0)
            return null;

        int sizeKey = Math.Max(SizeStepsPerPoint, (int)MathF.Round(fontSize * SizeStepsPerPoint));
        var (face, synthetic) = variants.Resolve(primary, style);
        var key = new StackKey(face, sizeKey, synthetic);

        if (!_stacks.TryGetValue(key, out var stack))
        {
            stack = FontStack.Create(face, _fallbackTemplates, sizeKey / (float)SizeStepsPerPoint, key.Style, Language);
            if (stack == null)
            {
                _logger.LogWarning("Could not create a {Size}pt font copy: {Error}", fontSize, SDL3.SDL.GetError());
                return null;
            }

            _stacks[key] = stack;
        }

        stack.LastUsedFrame = _frame;
        return stack;
    }

    public void BeginFrame()
    {
        if (_disposed)
            return;

        _frame++;

        foreach (var stack in _retired)
            stack.Dispose();

        _retired.Clear();

        foreach (var stack in _stacks.Values)
            stack.EvictTexts(_frame, MaxTextAgeFrames, MaxTextsPerStack);

        if (_stacks.Count > MaxStacks)
        {
            var stale = _stacks
                .Where(pair => pair.Value.LastUsedFrame < _frame - 1)
                .OrderBy(pair => pair.Value.LastUsedFrame)
                .Take(_stacks.Count - MaxStacks)
                .ToList();

            foreach (var (key, stack) in stale)
            {
                _stacks.Remove(key);
                stack.Dispose();
            }
        }
    }

    public bool TryGetQuads(FontStack stack, ReadOnlySpan<char> text, List<GlyphQuad> quads)
    {
        if (_engine == 0 || _disposed || text.IsEmpty)
            return false;

        var runs = ScriptItemizer.Itemize(text);
        if (runs == null)
            return TryAppendRun(stack, text, 0f, false, quads);

        float x = 0f;
        foreach (var run in runs)
        {
            var piece = text.Slice(run.Start, run.Length);
            if (!TryAppendRun(stack, piece, x, run.ForceLeftToRight, quads))
                return false;

            x += stack.MeasureWidth(piece);
        }

        return true;
    }

    private bool TryAppendRun(
        FontStack stack,
        ReadOnlySpan<char> text,
        float x,
        bool forceLeftToRight,
        List<GlyphQuad> quads)
    {
        if (!stack.TryGetText(text, _frame, forceLeftToRight, out nint ttfText))
        {
            string key = text.ToString();
            ttfText = TTF.CreateText(_engine, stack.Font, key, 0);
            if (ttfText == 0)
                return false;

            // Arabic-Indic digits would otherwise be taken for right-to-left text and come out reversed.
            if (forceLeftToRight)
                TTF.SetTextDirection(ttfText, TTF.Direction.LTR);

            stack.AddText(key, ttfText, _frame, forceLeftToRight);
        }

        ReadSequences(ttfText, x, quads);
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        foreach (var stack in _stacks.Values)
            stack.Dispose();

        foreach (var stack in _retired)
            stack.Dispose();

        _stacks.Clear();
        _retired.Clear();
        _disposed = true;

        if (_engine != 0)
        {
            TTF.DestroyGPUTextEngine(_engine);
            _engine = 0;
        }
    }

    private static void ReadSequences(nint ttfText, float x, List<GlyphQuad> quads)
    {
        var sequence = (DrawSequence*)TTF.GetGPUTextDrawData(ttfText);

        for (; sequence != null; sequence = sequence->Next)
        {
            if (sequence->AtlasTexture == 0 || sequence->XY == null || sequence->UV == null)
                continue;

            bool isColor = sequence->ImageType == ColorImageType;
            if (!isColor && sequence->ImageType != AlphaImageType)
                continue;

            for (int v = 0; v + 3 < sequence->NumVertices; v += 4)
            {
                var topLeft = sequence->XY[v];
                var bottomRight = sequence->XY[v + 2];
                var uvTopLeft = sequence->UV[v];
                var uvBottomRight = sequence->UV[v + 2];

                quads.Add(new GlyphQuad(
                    sequence->AtlasTexture,
                    isColor,
                    x + topLeft.X,
                    -topLeft.Y,
                    bottomRight.X - topLeft.X,
                    topLeft.Y - bottomRight.Y,
                    uvTopLeft.X,
                    uvTopLeft.Y,
                    uvBottomRight.X,
                    uvBottomRight.Y));
            }
        }
    }

    private readonly record struct StackKey(nint Primary, int SizeKey, TextStyle Style);

    // TTF_GPUAtlasDrawSequence including the Next link that the SDL3-CS struct omits.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct DrawSequence
    {
        public nint AtlasTexture;
        public Vector2* XY;
        public Vector2* UV;
        public int NumVertices;
        public int* Indices;
        public int NumIndices;
        public int ImageType;
        public DrawSequence* Next;
    }
}
