using Brine2D.Rendering;
using Brine2D.Rendering.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SDL3;

namespace Brine2D.Tests.Rendering;

[Collection(TextTestFonts.GpuCollection)]
public sealed class ShapedTextCacheTests : IDisposable
{
    private readonly SDL3FontLoader _loader = new(NullLogger<SDL3FontLoader>.Instance, NullLoggerFactory.Instance);
    private readonly List<ShapedTextCache> _caches = new();
    private readonly string _fontPath = TextTestFonts.ExtractNotoSans();
    private readonly List<string> _tempFiles = new();
    private nint _device;

    public void Dispose()
    {
        foreach (var cache in _caches)
            cache.Dispose();

        if (_device != 0)
            SDL.DestroyGPUDevice(_device);

        _loader.Dispose();
        File.Delete(_fontPath);

        foreach (var file in _tempFiles)
            File.Delete(file);
    }

    private nint LoadEmbedded(string fileName) =>
        ((SDL3Font)_loader.LoadFont(TextTestFonts.ExtractEmbeddedFont(fileName, _tempFiles), 16)).Handle;

    private (ShapedTextCache Cache, nint Primary) CreateCache(bool attachDevice, params string[] fallbackPaths)
    {
        var cache = new ShapedTextCache(NullLogger.Instance);
        _caches.Add(cache);

        var primary = (SDL3Font)_loader.LoadFont(_fontPath, 16);
        cache.SetFallbackTemplates(fallbackPaths.Select(path => ((SDL3Font)_loader.LoadFont(path, 16)).Handle));

        if (attachDevice)
        {
            _device = TextTestFonts.TryCreateHeadlessGpuDevice();
            cache.AttachDevice(_device);
        }

        return (cache, primary.Handle);
    }

    private static List<GlyphQuad> Quads(ShapedTextCache cache, FontStack stack, string text)
    {
        var quads = new List<GlyphQuad>();
        Assert.True(cache.TryGetQuads(stack, text, quads));
        return quads;
    }

    [Fact]
    public void GetStack_SameSizeAndStyle_ReturnsTheSameStack()
    {
        var (cache, primary) = CreateCache(false);

        var first = cache.GetStack(primary, 16f, TextStyle.Normal);
        var second = cache.GetStack(primary, 16.1f, TextStyle.Underline);

        Assert.NotNull(first);
        Assert.Same(first, second);
    }

    [Fact]
    public void GetStack_DifferentSizeOrBoldOrItalic_ReturnsDistinctStacks()
    {
        var (cache, primary) = CreateCache(false);

        var regular = cache.GetStack(primary, 16f, TextStyle.Normal);
        var large = cache.GetStack(primary, 32f, TextStyle.Normal);
        var bold = cache.GetStack(primary, 16f, TextStyle.Bold);
        var italic = cache.GetStack(primary, 16f, TextStyle.Italic);

        Assert.Equal(4, new[] { regular, large, bold, italic }.Distinct().Count());
    }

    [Fact]
    public void GetStack_WithBoldFace_UsesTheFaceAndSharesItAcrossRequests()
    {
        var (cache, primary) = CreateCache(false);
        var bold = LoadEmbedded("NotoSans-Bold.ttf");
        var variants = new FontVariants(bold, 0, 0);

        var first = cache.GetStack(primary, 16f, TextStyle.Bold, variants)!;
        var second = cache.GetStack(bold, 16f, TextStyle.Normal)!;
        var regular = cache.GetStack(primary, 16f, TextStyle.Normal, variants)!;

        Assert.Same(first, second);
        Assert.NotSame(first, regular);
        Assert.Equal(TTF.FontStyleFlags.Bold, TTF.GetFontStyle(first.Font));
        Assert.Equal(TTF.FontStyleFlags.Normal, TTF.GetFontStyle(regular.Font));
    }

    [Fact]
    public void GetStack_BoldItalicWithOnlyABoldFace_UsesADistinctStackFromBold()
    {
        var (cache, primary) = CreateCache(false);
        var variants = new FontVariants(LoadEmbedded("NotoSans-Bold.ttf"), 0, 0);

        var bold = cache.GetStack(primary, 16f, TextStyle.Bold, variants)!;
        var boldItalic = cache.GetStack(primary, 16f, TextStyle.Bold | TextStyle.Italic, variants)!;

        Assert.NotSame(bold, boldItalic);
        Assert.Equal(TTF.FontStyleFlags.Bold | TTF.FontStyleFlags.Italic, TTF.GetFontStyle(boldItalic.Font));
    }

    [Fact]
    public void GetStack_BoldWithoutAFace_SynthesizesBold()
    {
        var (cache, primary) = CreateCache(false);

        var stack = cache.GetStack(primary, 16f, TextStyle.Bold, FontVariants.None)!;

        Assert.Equal(TTF.FontStyleFlags.Bold, TTF.GetFontStyle(stack.Font));
    }

    [Fact]
    public void GetStack_RealBoldFace_IsWiderThanTheRegularFace()
    {
        var (cache, primary) = CreateCache(false);
        var bold = LoadEmbedded("NotoSans-Bold.ttf");

        float regular = cache.GetStack(primary, 16f, TextStyle.Normal)!.MeasureWidth("Hello world");
        float real = cache.GetStack(primary, 16f, TextStyle.Bold, new FontVariants(bold, 0, 0))!.MeasureWidth("Hello world");

        Assert.True(real > regular);
    }

    [Fact]
    public void GetStack_ZeroHandle_ReturnsNull()
    {
        var (cache, _) = CreateCache(false);

        Assert.Null(cache.GetStack(0, 16f, TextStyle.Normal));
    }

    [Fact]
    public void FontStack_MetricsArePositive()
    {
        var (cache, primary) = CreateCache(false);

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;

        Assert.True(stack.Ascent > 0);
        Assert.True(stack.Height > stack.Ascent);
    }

    [Fact]
    public void MeasureWidth_ScalesWithFontSize()
    {
        var (cache, primary) = CreateCache(false);

        float small = cache.GetStack(primary, 16f, TextStyle.Normal)!.MeasureWidth("Hello, world");
        float large = cache.GetStack(primary, 32f, TextStyle.Normal)!.MeasureWidth("Hello, world");

        Assert.InRange(large / small, 1.8f, 2.2f);
    }

    [Fact]
    public void MeasureWidth_EmptyText_IsZero_AndRepeatedCallsAgree()
    {
        var (cache, primary) = CreateCache(false);
        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;

        Assert.Equal(0f, stack.MeasureWidth(""));
        Assert.Equal(stack.MeasureWidth("Hello"), stack.MeasureWidth("Hello"));
        Assert.True(stack.MeasureWidth("Hello") > 0f);
    }

    [Fact]
    public void MeasureWidth_IncludesTrailingSpace()
    {
        var (cache, primary) = CreateCache(false);
        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;

        Assert.True(stack.MeasureWidth("Hello ") > stack.MeasureWidth("Hello"));
    }

    [Fact]
    public void TryGetQuads_WithoutDevice_ReturnsFalse()
    {
        var (cache, primary) = CreateCache(false);
        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;

        Assert.False(cache.CanDraw);
        Assert.False(cache.TryGetQuads(stack, "Hello", new List<GlyphQuad>()));
    }

    [Fact]
    public void TryGetQuads_Latin_ProducesOneAlphaQuadPerGlyphInReadingOrder()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;
        var quads = Quads(cache, stack, "Hello");

        Assert.Equal(5, quads.Count);
        Assert.All(quads, q =>
        {
            Assert.False(q.IsColor);
            Assert.NotEqual(0, q.Texture);
            Assert.True(q.Width > 0 && q.Height > 0);
            Assert.InRange(q.U1, 0f, 1f);
            Assert.InRange(q.V2, 0f, 1f);
            Assert.True(q.U2 > q.U1 && q.V2 > q.V1);
        });
        Assert.Equal(quads.OrderBy(q => q.X), quads);
    }

    [Fact]
    public void TryGetQuads_StaysInsideTheFontHeight()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 32f, TextStyle.Normal)!;
        var quads = Quads(cache, stack, "Hxg");

        Assert.All(quads, q =>
        {
            Assert.True(q.Y >= -1f);
            Assert.True(q.Y + q.Height <= stack.Height + 1f);
        });
    }

    [Fact]
    public void TryGetQuads_SameText_ReusesTheShapedText()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;
        Quads(cache, stack, "Hello");
        Quads(cache, stack, "Hello");

        Assert.Equal(1, stack.TextCount);
    }

    [Fact]
    public void BeginFrame_EvictsTextsThatAreNoLongerUsed()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;
        Quads(cache, stack, "stale");
        Quads(cache, stack, "fresh");

        for (int i = 0; i <= ShapedTextCache.MaxTextAgeFrames; i++)
        {
            cache.BeginFrame();
            cache.TryGetQuads(stack, "fresh", new List<GlyphQuad>());
        }

        Assert.Equal(1, stack.TextCount);
    }

    [Fact]
    public void BeginFrame_TrimsTextsBeyondThePerStackLimit()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 12f, TextStyle.Normal)!;
        for (int i = 0; i < ShapedTextCache.MaxTextsPerStack + 10; i++)
            Quads(cache, stack, "n" + i);

        cache.BeginFrame();

        Assert.Equal(ShapedTextCache.MaxTextsPerStack, stack.TextCount);
    }

    [Fact]
    public void BeginFrame_TrimsTheLeastRecentlyUsedTextsFirst()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 12f, TextStyle.Normal)!;
        Quads(cache, stack, "keep");
        Quads(cache, stack, "drop");

        cache.BeginFrame();
        Quads(cache, stack, "keep");
        for (int i = 0; i < ShapedTextCache.MaxTextsPerStack - 1; i++)
            Quads(cache, stack, "n" + i);

        cache.BeginFrame();

        Assert.Equal(ShapedTextCache.MaxTextsPerStack, stack.TextCount);
        Quads(cache, stack, "keep");
        Assert.Equal(ShapedTextCache.MaxTextsPerStack, stack.TextCount);
        Quads(cache, stack, "drop");
        Assert.Equal(ShapedTextCache.MaxTextsPerStack + 1, stack.TextCount);
    }

    [Fact]
    public void BeginFrame_WithAConstantFlowOfNewTexts_StaysWithinTheLimitAndKeepsLiveTextsDrawable()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 12f, TextStyle.Normal)!;
        for (int frame = 0; frame < 12; frame++)
        {
            cache.BeginFrame();
            Quads(cache, stack, "hud");

            for (int i = 0; i < 300; i++)
                Quads(cache, stack, $"f{frame}-{i}");

            Assert.NotEmpty(Quads(cache, stack, "hud"));
        }

        cache.BeginFrame();

        Assert.True(stack.TextCount <= ShapedTextCache.MaxTextsPerStack);
        Assert.NotEmpty(Quads(cache, stack, "hud"));
    }

    [Fact]
    public void RetireAll_KeepsStacksAliveUntilTheNextFrame()
    {
        var (cache, primary) = CreateCache(true);
        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;
        stack.MeasureWidth("Hello");

        cache.RetireAll();

        Assert.Equal(0, cache.StackCount);
        Assert.Equal(1, cache.RetiredStackCount);
        Assert.True(stack.MeasureWidth("Hello") > 0f);

        cache.BeginFrame();

        Assert.Equal(0, cache.RetiredStackCount);
        Assert.Equal(0f, stack.MeasureWidth("Hello"));
    }

    [Fact]
    public void BeginFrame_EvictsLeastRecentlyUsedStacksBeyondTheLimit()
    {
        var (cache, primary) = CreateCache(false);
        for (int i = 0; i < ShapedTextCache.MaxStacks + 5; i++)
            cache.GetStack(primary, 8f + i, TextStyle.Normal);

        cache.BeginFrame();
        Assert.Equal(ShapedTextCache.MaxStacks + 5, cache.StackCount);

        cache.BeginFrame();
        Assert.Equal(ShapedTextCache.MaxStacks, cache.StackCount);
    }

    [Fact]
    public void SetFallbackTemplates_RetiresExistingStacks()
    {
        var (cache, primary) = CreateCache(false);
        cache.GetStack(primary, 16f, TextStyle.Normal);

        cache.SetFallbackTemplates(Array.Empty<nint>());

        Assert.Equal(0, cache.StackCount);
        Assert.Equal(1, cache.RetiredStackCount);
    }

    [Fact]
    public void SetLanguage_ChangedValue_RetiresExistingStacks()
    {
        var (cache, primary) = CreateCache(false);
        cache.GetStack(primary, 16f, TextStyle.Normal);

        cache.SetLanguage(" ja ");

        Assert.Equal("ja", cache.Language);
        Assert.Equal(0, cache.StackCount);
        Assert.Equal(1, cache.RetiredStackCount);
    }

    [Fact]
    public void SetLanguage_SameValue_KeepsExistingStacks()
    {
        var (cache, primary) = CreateCache(false);
        cache.SetLanguage("ja");
        cache.GetStack(primary, 16f, TextStyle.Normal);

        cache.SetLanguage("ja");

        Assert.Equal(1, cache.StackCount);
        Assert.Equal(0, cache.RetiredStackCount);
    }

    [Fact]
    public void SetLanguage_Blank_ClearsTheLanguage()
    {
        var (cache, _) = CreateCache(false);
        cache.SetLanguage("ko");

        cache.SetLanguage("  ");

        Assert.Null(cache.Language);
    }

    [Fact]
    public void GetStack_WithLanguage_StillMeasuresText()
    {
        var (cache, primary) = CreateCache(false);
        cache.SetLanguage("zh-Hant");

        var stack = cache.GetStack(primary, 16f, TextStyle.Normal);

        Assert.NotNull(stack);
        Assert.True(stack.MeasureWidth("Hello") > 0f);
    }

    [Fact]
    public void TryGetQuads_WithCjkFallback_UsesDistinctGlyphsForEachIdeograph()
    {
        if (!File.Exists(TextTestFonts.CjkFontPath))
            return;

        var (cache, primary) = CreateCache(true, TextTestFonts.CjkFontPath);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;
        var quads = Quads(cache, stack, "\u4F60\u597D\u4E16\u754C");

        Assert.Equal(4, quads.Count);
        Assert.Equal(4, quads.Select(q => (q.U1, q.V1)).Distinct().Count());
        Assert.True(stack.MeasureWidth("\u4F60\u597D\u4E16\u754C") >= 4 * 14f);
    }

    [Fact]
    public void TryGetQuads_WithoutFallback_IdeographsShareTheMissingGlyph()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 16f, TextStyle.Normal)!;
        var quads = Quads(cache, stack, "\u4F60\u597D");

        Assert.Single(quads.Select(q => (q.U1, q.V1)).Distinct());
    }

    [Fact]
    public void TryGetQuads_ArabicWithFallback_ShapesAndStaysWithinMeasuredWidth()
    {
        if (!File.Exists(TextTestFonts.ArabicFontPath))
            return;

        var (cache, primary) = CreateCache(true, TextTestFonts.ArabicFontPath);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;
        const string text = "abc \u0645\u0631\u062D\u0628\u0627";
        var quads = Quads(cache, stack, text);

        Assert.NotEmpty(quads);
        float width = stack.MeasureWidth(text);
        Assert.True(quads.Max(q => q.X + q.Width) <= width + 2f);
        Assert.True(quads.Min(q => q.X) >= -2f);
    }

    [Fact]
    public void TryGetQuads_ArabicWord_UsesJoinedFormsPlacedRightToLeft()
    {
        if (!File.Exists(TextTestFonts.ArabicFontPath))
            return;

        var (cache, primary) = CreateCache(true, TextTestFonts.ArabicFontPath);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;
        var isolatedFirstLetter = Assert.Single(Quads(cache, stack, "\u0645"));
        var word = Quads(cache, stack, "\u0645\u0631\u062D\u0628\u0627");

        var rightmost = word.MaxBy(q => q.X);
        Assert.Equal(5, word.Count);
        Assert.NotEqual((isolatedFirstLetter.U1, isolatedFirstLetter.V1), (rightmost.U1, rightmost.V1));
    }

    [Fact]
    public void TryGetQuads_Emoji_ProducesColorQuads()
    {
        if (!File.Exists(TextTestFonts.EmojiFontPath))
            return;

        var (cache, primary) = CreateCache(true, TextTestFonts.EmojiFontPath);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;
        var quads = Quads(cache, stack, "a\U0001F600");

        Assert.Contains(quads, q => q.IsColor);
        Assert.Contains(quads, q => !q.IsColor);
    }

    [Theory]
    [InlineData("\u0661\u0662\u0663")]
    [InlineData("\u06F1\u06F2\u06F3")]
    public void TryGetQuads_LoneArabicIndicNumber_ReadsLeftToRight(string digits)
    {
        if (!File.Exists(TextTestFonts.ArabicFontPath))
            return;

        var (cache, primary) = CreateCache(true, TextTestFonts.ArabicFontPath);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;
        var firstDigit = Assert.Single(Quads(cache, stack, digits[..1]));
        var lastDigit = Assert.Single(Quads(cache, stack, digits[^1..]));

        var quads = Quads(cache, stack, digits).OrderBy(q => q.X).ToList();

        Assert.Equal(3, quads.Count);
        Assert.Equal((firstDigit.U1, firstDigit.V1), (quads[0].U1, quads[0].V1));
        Assert.Equal((lastDigit.U1, lastDigit.V1), (quads[^1].U1, quads[^1].V1));
    }

    [Fact]
    public void TryGetQuads_ForcedLeftToRightText_IsCachedApartFromUnforcedText()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;
        Quads(cache, stack, "\u0661\u0662\u0663");

        Assert.Equal(1, stack.TextCount);
        Assert.True(stack.TryGetText("\u0661\u0662\u0663", cache.Frame, true, out _));
        Assert.False(stack.TryGetText("\u0661\u0662\u0663", cache.Frame, false, out _));
    }

    [Fact]
    public void BeginFrame_EvictsForcedLeftToRightTextsToo()
    {
        var (cache, primary) = CreateCache(true);
        if (!cache.CanDraw)
            return;

        var stack = cache.GetStack(primary, 24f, TextStyle.Normal)!;
        Quads(cache, stack, "\u0661\u0662\u0663");
        Assert.Equal(1, stack.TextCount);

        for (int i = 0; i <= ShapedTextCache.MaxTextAgeFrames; i++)
        {
            stack.LastUsedFrame = cache.Frame;
            cache.BeginFrame();
        }

        Assert.Equal(0, stack.TextCount);
    }

    [Fact]
    public void Dispose_IsIdempotent_AndDisablesFurtherUse()
    {
        var (cache, primary) = CreateCache(true);

        cache.Dispose();
        var exception = Record.Exception(cache.Dispose);

        Assert.Null(exception);
        Assert.Null(cache.GetStack(primary, 16f, TextStyle.Normal));
        Assert.False(cache.CanDraw);
    }
}
