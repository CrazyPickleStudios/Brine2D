using Brine2D.Core;
using Brine2D.Rendering;
using Brine2D.Rendering.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brine2D.Tests.Rendering;

[Collection(TextTestFonts.GpuCollection)]
public sealed class TextDrawingRegressionTests : IDisposable
{
    private const int TargetWidth = 240;
    private const int TargetHeight = 150;

    private readonly SDL3FontLoader _loader = new(NullLogger<SDL3FontLoader>.Instance, NullLoggerFactory.Instance);
    private readonly List<string> _tempFiles = new();

    public void Dispose()
    {
        _loader.Dispose();

        foreach (var file in _tempFiles)
            File.Delete(file);
    }

    [Fact]
    public async Task DrawText_LatinCjkAndEmoji_ProduceVisiblePixels()
    {
        var fallbacks = new[] { TextTestFonts.CjkFontPath, TextTestFonts.EmojiFontPath }
            .Where(File.Exists)
            .ToList();

        var pixels = await OnDedicatedThread(() => TryRender(
            new RenderingOptions { UseSystemFallbackFonts = false, FallbackFontPaths = fallbacks },
            renderer =>
            {
                renderer.DrawText("Hello World", 10f, 10f, new Color(255, 255, 255, 255));
                renderer.DrawText("\u4F60\u597D\u4E16\u754C", 10f, 60f, new Color(255, 255, 255, 255));
                renderer.DrawText("\U0001F600\U0001F680", 10f, 110f, new Color(255, 255, 255, 255));
            }));

        if (pixels is null)
            return;

        Assert.True(CountLitPixels(pixels, 0, 50) > 100, "Latin text did not draw");

        if (File.Exists(TextTestFonts.CjkFontPath))
            Assert.True(CountLitPixels(pixels, 50, 100) > 100, "CJK text did not draw");

        if (File.Exists(TextTestFonts.EmojiFontPath))
            Assert.True(CountColorfulPixels(pixels, 100, 150) > 50, "Color emoji did not draw in color");
    }

    [Fact]
    public async Task DrawText_WithOutline_DrawsOutlineColorAroundWhiteText()
    {
        var pixels = await OnDedicatedThread(() => TryRender(new RenderingOptions { UseSystemFallbackFonts = false }, renderer =>
        {
            renderer.DrawText("Hi", 20f, 10f, new TextRenderOptions
            {
                FontSize = 32f,
                Color = new Color(255, 255, 255, 255),
                OutlineThickness = 4f,
                OutlineColor = new Color(255, 0, 0, 255)
            });
            renderer.DrawText("Hi", 140f, 10f, new TextRenderOptions { FontSize = 32f });
        }));

        if (pixels is null)
            return;

        Assert.True(CountPixels(pixels, 0, 120, 0, TargetHeight, IsRed) > 100, "Outline did not draw");
        Assert.True(CountPixels(pixels, 0, 120, 0, TargetHeight, IsWhite) > 50, "Text did not draw over the outline");
        Assert.Equal(0, CountPixels(pixels, 130, TargetWidth, 0, TargetHeight, IsRed));
    }

    [Fact]
    public async Task DrawText_WithoutOutlineThickness_DoesNotDrawAnOutline()
    {
        var pixels = await OnDedicatedThread(() => TryRender(new RenderingOptions { UseSystemFallbackFonts = false }, renderer =>
            renderer.DrawText("Hi", 20f, 10f, new TextRenderOptions
            {
                FontSize = 32f,
                OutlineColor = new Color(255, 0, 0, 255)
            })));

        if (pixels is null)
            return;

        Assert.Equal(0, CountPixels(pixels, 0, TargetWidth, 0, TargetHeight, IsRed));
    }

    [Fact]
    public async Task DrawText_FontWithoutFontSize_DrawsAtTheFontsOwnSize()
    {
        var fontPath = TextTestFonts.ExtractEmbeddedFont("NotoSans-Regular.ttf", _tempFiles);
        var small = _loader.LoadFont(fontPath, 16);
        var large = _loader.LoadFont(fontPath, 56);

        var pixels = await OnDedicatedThread(() => TryRender(new RenderingOptions { UseSystemFallbackFonts = false }, renderer =>
        {
            renderer.DrawText("H", 10f, 10f, new TextRenderOptions { Font = small });
            renderer.DrawText("H", 120f, 10f, new TextRenderOptions { Font = large });
        }));

        if (pixels is null)
            return;

        int smallHeight = LitRowSpan(pixels, 0, 120);
        int largeHeight = LitRowSpan(pixels, 120, TargetWidth);
        Assert.True(largeHeight > smallHeight * 2, $"Large font drew {largeHeight}px tall versus {smallHeight}px");
    }

    // SDL windows belong to the thread that created them, so one thread must create, use and destroy the renderer.
    private static Task<T> OnDedicatedThread<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });

        thread.Start();
        return completion.Task;
    }

    private byte[]? TryRender(RenderingOptions options, Action<SDL3Renderer> draw)
    {
        var renderer = new SDL3Renderer(
            NullLogger<SDL3Renderer>.Instance,
            NullLoggerFactory.Instance,
            options,
            new WindowOptions { Width = TargetWidth, Height = TargetHeight },
            null,
            null,
            _loader,
            null);

        try
        {
            renderer.InitializeAsync().GetAwaiter().GetResult();
        }
        catch (InvalidOperationException)
        {
            renderer.Dispose();
            return null;
        }

        try
        {
            var target = renderer.CreateRenderTarget(TargetWidth, TargetHeight);
            renderer.BeginFrame();
            renderer.PushRenderTarget(target);
            renderer.DrawRectangleFilled(0, 0, TargetWidth, TargetHeight, Color.Black);
            draw(renderer);
            renderer.PopRenderTarget();
            renderer.EndFrame();

            return renderer.ReadPixelsAsync(target.Texture).GetAwaiter().GetResult();
        }
        finally
        {
            renderer.Dispose();
        }
    }

    // Render targets read back as BGRA.
    private static bool IsRed(byte b, byte g, byte r) => r > 150 && g < 80 && b < 80;

    private static bool IsWhite(byte b, byte g, byte r) => r > 200 && g > 200 && b > 200;

    private static int CountPixels(byte[] pixels, int left, int right, int top, int bottom, Func<byte, byte, byte, bool> match)
    {
        var count = 0;
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var i = (y * TargetWidth + x) * 4;
                if (match(pixels[i], pixels[i + 1], pixels[i + 2]))
                    count++;
            }
        }

        return count;
    }

    private static int LitRowSpan(byte[] pixels, int left, int right)
    {
        int first = -1;
        int last = -1;
        for (var y = 0; y < TargetHeight; y++)
        {
            if (CountPixels(pixels, left, right, y, y + 1, (r, g, b) => Math.Max(r, Math.Max(g, b)) > 100) == 0)
                continue;

            if (first < 0)
                first = y;
            last = y;
        }

        return first < 0 ? 0 : last - first + 1;
    }

    private static int CountLitPixels(byte[] pixels, int top, int bottom)
    {
        var count = 0;
        for (var y = top; y < bottom; y++)
        {
            for (var x = 0; x < TargetWidth; x++)
            {
                var i = (y * TargetWidth + x) * 4;
                if (Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) > 100)
                    count++;
            }
        }

        return count;
    }

    private static int CountColorfulPixels(byte[] pixels, int top, int bottom)
    {
        var count = 0;
        for (var y = top; y < bottom; y++)
        {
            for (var x = 0; x < TargetWidth; x++)
            {
                var i = (y * TargetWidth + x) * 4;
                var max = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2]));
                var min = Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2]));
                if (max - min > 60)
                    count++;
            }
        }

        return count;
    }
}
