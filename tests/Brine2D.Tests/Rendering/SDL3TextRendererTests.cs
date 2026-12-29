using Brine2D.Rendering;
using Brine2D.Rendering.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SDL3;

namespace Brine2D.Tests.Rendering;

public sealed class SDL3TextRendererTests : IDisposable
{
    private const string HanText = "\u4F60\u597D\u4E16\u754C";

    private readonly SDL3FontLoader _loader = new(NullLogger<SDL3FontLoader>.Instance, NullLoggerFactory.Instance);
    private readonly List<string> _tempFiles = new();

    public void Dispose()
    {
        _loader.Dispose();

        foreach (var file in _tempFiles)
            File.Delete(file);
    }

    [Fact]
    public async Task LoadDefaultFont_MeasuresLatinText()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var size = renderer.MeasureText("Hello");

        Assert.NotNull(renderer.DefaultFont);
        Assert.True(size.X > 0);
        Assert.True(size.Y > 0);
    }

    [Fact]
    public async Task MeasureText_EmptyText_IsZero()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        Assert.Equal(System.Numerics.Vector2.Zero, renderer.MeasureText(""));
    }

    [Fact]
    public void MeasureText_WithoutFont_IsZero()
    {
        using var renderer = CreateRenderer(new RenderingOptions());

        Assert.Equal(System.Numerics.Vector2.Zero, renderer.MeasureText("Hello"));
    }

    [Fact]
    public async Task MeasureText_LargerFontSize_ScalesWidthAndHeight()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var small = renderer.MeasureText("Hello world", 16f);
        var large = renderer.MeasureText("Hello world", 32f);

        Assert.InRange(large.X / small.X, 1.8f, 2.2f);
        Assert.InRange(large.Y / small.Y, 1.8f, 2.2f);
    }

    [Fact]
    public async Task MeasureText_MultipleLines_StacksHeightAndKeepsWidestWidth()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var single = renderer.MeasureText("Hello world");
        var multi = renderer.MeasureText("Hello world\nhi\nthere");

        Assert.Equal(single.X, multi.X);
        Assert.Equal(single.Y * 3, multi.Y, 0.01f);
    }

    [Fact]
    public async Task MeasureText_LineSpacing_ScalesHeightOnly()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var normal = renderer.MeasureText("Hello", 16f, 1f);
        var spaced = renderer.MeasureText("Hello", 16f, 2f);

        Assert.Equal(normal.X, spaced.X);
        Assert.Equal(normal.Y * 2, spaced.Y, 0.01f);
    }

    [Fact]
    public async Task MeasureTextWithOptions_MaxWidth_ReturnsMaxWidthAndWrappedHeight()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        const string text = "The quick brown fox jumps over the lazy dog";

        var oneLine = renderer.MeasureTextWithOptions(text, new TextRenderOptions { FontSize = 16f });
        var wrapped = renderer.MeasureTextWithOptions(text, new TextRenderOptions { FontSize = 16f, MaxWidth = oneLine.X / 3 });

        Assert.Equal(oneLine.X / 3, wrapped.X);
        Assert.True(wrapped.Y >= oneLine.Y * 3);
    }

    [Fact]
    public async Task MeasureTextWithOptions_Markup_IgnoresTagsInTheMeasurement()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var plain = renderer.MeasureTextWithOptions("[b]Hello[/b]", new TextRenderOptions());
        var markup = renderer.MeasureTextWithOptions("[b]Hello[/b]", new TextRenderOptions { ParseMarkup = true });

        Assert.True(markup.X < plain.X);
    }

    [Fact]
    public async Task MeasureTextWithOptions_MixedSizeRuns_UseTheTallestLine()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var small = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { FontSize = 16f });
        var mixed = renderer.MeasureTextWithOptions(
            "Hello [size=32]big[/size]",
            new TextRenderOptions { FontSize = 16f, ParseMarkup = true });

        Assert.True(mixed.Y > small.Y * 1.5f);
    }

    [Fact]
    public async Task NoFallbackFonts_CjkCharactersAreNarrowerThanWithAFallback()
    {
        if (!File.Exists(TextTestFonts.CjkFontPath))
            return;

        using var without = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        using var with = await CreateRendererAsync(new RenderingOptions
        {
            UseSystemFallbackFonts = false,
            FallbackFontPaths = [TextTestFonts.CjkFontPath]
        });

        Assert.True(with.MeasureText(HanText).X > without.MeasureText(HanText).X);
        Assert.True(with.MeasureText(HanText).X >= 4 * 14f);
    }

    [Fact]
    public async Task ConfiguredFallbackFont_DoesNotChangeLatinMeasurement()
    {
        if (!File.Exists(TextTestFonts.CjkFontPath))
            return;

        using var without = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        using var with = await CreateRendererAsync(new RenderingOptions
        {
            UseSystemFallbackFonts = false,
            FallbackFontPaths = [TextTestFonts.CjkFontPath]
        });

        Assert.Equal(without.MeasureText("Hello"), with.MeasureText("Hello"));
    }

    [Fact]
    public async Task RelativeFallbackPath_ResolvesAgainstAssetBasePath()
    {
        if (!File.Exists(TextTestFonts.CjkFontPath))
            return;

        var assetOptions = new Brine2D.Assets.AssetOptions { BasePath = Path.GetDirectoryName(TextTestFonts.CjkFontPath)! };
        using var without = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        using var with = CreateRenderer(
            new RenderingOptions
            {
                UseSystemFallbackFonts = false,
                FallbackFontPaths = [Path.GetFileName(TextTestFonts.CjkFontPath)]
            },
            assetOptions);
        await with.LoadDefaultFontAsync();

        Assert.True(with.MeasureText(HanText).X > without.MeasureText(HanText).X);
    }

    [Fact]
    public async Task MissingFallbackPath_IsSkippedAndTextStillMeasures()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions
        {
            UseSystemFallbackFonts = false,
            FallbackFontPaths = [Path.Combine(Path.GetTempPath(), "Brine2D.does-not-exist.ttf")]
        });

        Assert.True(renderer.MeasureText("Hello").X > 0);
    }

    [Fact]
    public async Task SetDefaultFont_AppliesConfiguredFallbacksToTheNewFont()
    {
        if (!File.Exists(TextTestFonts.CjkFontPath))
            return;

        using var renderer = CreateRenderer(new RenderingOptions
        {
            UseSystemFallbackFonts = false,
            FallbackFontPaths = [TextTestFonts.CjkFontPath]
        });
        await renderer.LoadDefaultFontAsync();

        renderer.SetDefaultFont(_loader.LoadFont(ExtractFont(), 20));

        Assert.True(renderer.MeasureText(HanText, 20f).X >= 4 * 18f);
    }

    [Fact]
    public async Task SetDefaultFont_Null_ClearsTheFont()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        renderer.SetDefaultFont(null);

        Assert.Null(renderer.DefaultFont);
        Assert.Equal(System.Numerics.Vector2.Zero, renderer.MeasureText("Hello"));
    }

    [Fact]
    public async Task CreateRuns_AppliesTheOptionsFontToRunsWithoutOne()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var font = _loader.LoadFont(ExtractFont(), 16);

        var runs = renderer.CreateRuns("Hello", new TextRenderOptions { Font = font, FontSize = 20f });

        var run = Assert.Single(runs);
        Assert.Same(font, run.Font);
        Assert.Equal(20f, run.FontSize);
    }

    [Fact]
    public async Task CreateRuns_WithoutAFontSize_LeavesTheRunSizeUnset()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var run = Assert.Single(renderer.CreateRuns("Hello", new TextRenderOptions()));

        Assert.Null(run.FontSize);
    }

    [Fact]
    public async Task MeasureTextWithOptions_CustomFontWithoutFontSize_UsesTheFontsOwnSize()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var small = _loader.LoadFont(ExtractFont(), 16);
        var large = _loader.LoadFont(ExtractFont(), 56);

        var smallSize = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { Font = small });
        var largeSize = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { Font = large });

        Assert.InRange(largeSize.X / smallSize.X, 3.2f, 3.8f);
        Assert.InRange(largeSize.Y / smallSize.Y, 3.2f, 3.8f);
    }

    [Fact]
    public async Task MeasureTextWithOptions_ExplicitFontSize_OverridesTheFontsOwnSize()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var large = _loader.LoadFont(ExtractFont(), 56);

        var fromFont = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { Font = large });
        var explicitSize = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { Font = large, FontSize = 28f });

        Assert.InRange(fromFont.X / explicitSize.X, 1.8f, 2.2f);
    }

    [Fact]
    public async Task MeasureTextWithOptions_NoFontAndNoFontSize_UsesTheDefaultFontSize()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var implicitSize = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions());
        var explicitSize = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { FontSize = renderer.DefaultFont!.Size });

        Assert.Equal(explicitSize, implicitSize);
    }

    [Fact]
    public async Task MeasureTextWithOptions_MarkupWithoutFontSize_UsesTheFontsOwnSize()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var large = _loader.LoadFont(ExtractFont(), 32);

        var plain = renderer.MeasureTextWithOptions("Hello", new TextRenderOptions { Font = large });
        var markup = renderer.MeasureTextWithOptions("[b]Hello[/b]", new TextRenderOptions { Font = large, ParseMarkup = true });

        Assert.True(markup.Y >= plain.Y * 0.95f);
    }

    [Fact]
    public async Task CreateTransientRuns_PlainText_MatchesCreateRunsAndReusesTheArray()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var font = _loader.LoadFont(ExtractFont(), 16);
        var options = new TextRenderOptions { Font = font, FontSize = 20f, Color = new Brine2D.Core.Color(10, 20, 30) };

        var expected = Assert.Single(renderer.CreateRuns("Hello", options));
        var first = renderer.CreateTransientRuns("Hello", options);
        var second = renderer.CreateTransientRuns("World", options);

        var run = Assert.Single(first);
        Assert.Same(first, second);
        Assert.Equal("World", run.Text);
        Assert.Same(expected.Font, run.Font);
        Assert.Equal(expected.FontSize, run.FontSize);
        Assert.Equal(expected.Color, run.Color);
    }

    [Fact]
    public async Task CreateTransientRuns_Markup_ReturnsTheParsedRuns()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var options = new TextRenderOptions { ParseMarkup = true };

        var runs = renderer.CreateTransientRuns("[b]Bold[/b] plain", options);

        Assert.Equal(renderer.CreateRuns("[b]Bold[/b] plain", options).Select(r => r.Text), runs.Select(r => r.Text));
        Assert.True(runs.Count > 1);
    }

    [Fact]
    public async Task MeasureText_RepeatedAndInterleavedCalls_KeepReturningTheSameSizes()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var multi = renderer.MeasureText("Hello world\nhi\nthere");
        var single = renderer.MeasureText("Hello");
        var withOptions = renderer.MeasureTextWithOptions("Hello world\nhi\nthere", new TextRenderOptions());

        Assert.Equal(multi, renderer.MeasureText("Hello world\nhi\nthere"));
        Assert.Equal(single, renderer.MeasureText("Hello"));
        Assert.Equal(multi, withOptions);
        Assert.Equal(multi, renderer.MeasureText("Hello world\nhi\nthere"));
    }

    [Fact]
    public async Task LayoutForDraw_MatchesLayout_AndIsNotDisturbedByMeasuring()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var runs = renderer.CreateTransientRuns("alpha beta gamma\ndelta", new TextRenderOptions());

        var expected = renderer.Layout(runs, 80f, 1.2f);
        var lines = renderer.LayoutForDraw(runs, 80f, 1.2f);
        renderer.MeasureText("something else entirely\nwith lines");
        renderer.MeasureTextWithOptions("and more", new TextRenderOptions());

        Assert.Equal(expected.Count, lines.Count);
        Assert.Equal(expected.Select(l => l.Width), lines.Select(l => l.Width));
        Assert.Equal(expected.Select(l => l.Segments.Count), lines.Select(l => l.Segments.Count));
    }

    [Fact]
    public async Task CreateRuns_WithoutAnOptionsFont_LeavesRunFontsUnset()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var runs = renderer.CreateRuns("Hello", new TextRenderOptions());

        Assert.Null(Assert.Single(runs).Font);
    }

    [Fact]
    public async Task MeasureText_WithACustomRunFont_UsesThatFontsGlyphs()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        if (!File.Exists(TextTestFonts.ArabicFontPath))
            return;

        var arial = _loader.LoadFont(TextTestFonts.ArabicFontPath, 16);

        var defaultWidth = renderer.MeasureTextWithOptions("Hello world", new TextRenderOptions());
        var arialWidth = renderer.MeasureTextWithOptions("Hello world", new TextRenderOptions { Font = arial });

        Assert.NotEqual(defaultWidth.X, arialWidth.X);
    }

    [Fact]
    public async Task LoadDefaultFont_AssignsRealBoldItalicAndBoldItalicFaces()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });

        var font = Assert.IsType<SDL3Font>(renderer.DefaultFont);

        Assert.True(font.BoldFont is { IsLoaded: true });
        Assert.True(font.ItalicFont is { IsLoaded: true });
        Assert.True(font.BoldItalicFont is { IsLoaded: true });
    }

    [Fact]
    public async Task MeasureTextRuns_BoldRun_UsesTheRealBoldFace()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var regular = new TextRun { Text = "The quick brown fox jumps over the lazy dog" };
        var bold = regular with { Style = TextStyle.Bold };
        var boldItalic = regular with { Style = TextStyle.Bold | TextStyle.Italic };

        float regularWidth = renderer.MeasureTextRuns([regular]).X;
        float boldWidth = renderer.MeasureTextRuns([bold]).X;
        float boldItalicWidth = renderer.MeasureTextRuns([boldItalic]).X;

        Assert.True(boldWidth > regularWidth);
        Assert.True(boldItalicWidth > regularWidth);
    }

    [Fact]
    public async Task GetStack_BoldAndItalic_UseTheStyleFacesWithoutSyntheticFlags()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var font = (SDL3Font)renderer.DefaultFont!;

        var bold = renderer.GetStack(new TextRun { Text = "a", Style = TextStyle.Bold });
        var italic = renderer.GetStack(new TextRun { Text = "a", Style = TextStyle.Italic });

        Assert.NotNull(bold);
        Assert.NotNull(italic);
        Assert.NotSame(bold, italic);
        Assert.Equal(TTF.FontStyleFlags.Bold, TTF.GetFontStyle(bold.Font));
        Assert.Equal(TTF.FontStyleFlags.Italic, TTF.GetFontStyle(italic.Font));
        Assert.True(font.Variants.Bold != 0);
    }

    [Fact]
    public async Task SetDefaultFont_ReplacesAndUnloadsTheEmbeddedStyleFaces()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var embedded = (SDL3Font)renderer.DefaultFont!;
        var bold = embedded.BoldFont!;

        renderer.SetDefaultFont(_loader.LoadFont(ExtractFont(), 16));

        Assert.False(bold.IsLoaded);
        Assert.Null(((SDL3Font)renderer.DefaultFont!).BoldFont);
        Assert.True(renderer.MeasureTextRuns([new TextRun { Text = "Hello", Style = TextStyle.Bold }]).X > 0);
    }

    [Fact]
    public async Task MeasureTextRuns_CustomFontWithAssignedBoldFace_UsesIt()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var custom = (SDL3Font)_loader.LoadFont(ExtractFont(), 16);
        var boldFace = (SDL3Font)_loader.LoadFont(TextTestFonts.ExtractEmbeddedFont("NotoSans-Bold.ttf", _tempFiles), 16);
        var run = new TextRun { Text = "Hello world", Font = custom, Style = TextStyle.Bold };

        float synthetic = renderer.MeasureTextRuns([run]).X;
        custom.SetStyleVariants(boldFace);
        float real = renderer.MeasureTextRuns([run]).X;

        Assert.NotEqual(synthetic, real);
    }

    [Fact]
    public async Task MeasureTextRuns_AssignedFaceThatWasDisposed_FallsBackToSyntheticStyle()
    {
        using var renderer = await CreateRendererAsync(new RenderingOptions { UseSystemFallbackFonts = false });
        var custom = (SDL3Font)_loader.LoadFont(ExtractFont(), 16);
        var boldFace = (SDL3Font)_loader.LoadFont(TextTestFonts.ExtractEmbeddedFont("NotoSans-Bold.ttf", _tempFiles), 16);
        custom.SetStyleVariants(boldFace);
        boldFace.Dispose();

        float width = renderer.MeasureTextRuns([new TextRun { Text = "Hello", Font = custom, Style = TextStyle.Bold }]).X;

        Assert.True(width > 0);
    }

    [Fact]
    public async Task Dispose_WithFallbackFonts_DoesNotThrow()
    {
        if (!File.Exists(TextTestFonts.CjkFontPath))
            return;

        var renderer = await CreateRendererAsync(new RenderingOptions
        {
            UseSystemFallbackFonts = false,
            FallbackFontPaths = [TextTestFonts.CjkFontPath]
        });
        renderer.MeasureText(HanText);

        var exception = Record.Exception(renderer.Dispose);

        Assert.Null(exception);
    }

    private SDL3TextRenderer CreateRenderer(RenderingOptions options, Brine2D.Assets.AssetOptions? assetOptions = null) =>
        new(NullLogger<SDL3TextRenderer>.Instance, NullLoggerFactory.Instance, _loader, options, assetOptions);

    private async Task<SDL3TextRenderer> CreateRendererAsync(RenderingOptions options)
    {
        var renderer = CreateRenderer(options);
        await renderer.LoadDefaultFontAsync();
        return renderer;
    }

    private string ExtractFont()
    {
        var path = TextTestFonts.ExtractNotoSans();
        _tempFiles.Add(path);
        return path;
    }
}
