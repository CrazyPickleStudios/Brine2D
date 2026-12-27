using Brine2D.Core;
using Brine2D.Rendering.Text;
using Microsoft.Extensions.Logging;
using System.Numerics;

namespace Brine2D.Rendering;

internal sealed partial class SDL3Renderer
{
    private readonly List<GlyphQuad> _glyphQuads = new();
    private bool _textUnavailableWarningLogged;

    public void DrawText(string text, float x, float y, Color color)
    {
        DrawText(text, x, y, new TextRenderOptions
        {
            Color = color
        });
    }

    public void DrawText(string text, float x, float y, TextRenderOptions options)
    {
        ThrowIfNotInitialized();

        if (!_frameManager.HasActiveFrame)
            return;

        if (string.IsNullOrEmpty(text))
            return;

        RenderTextRuns(_textRenderer.CreateTransientRuns(text, options), x, y, options);
    }

    public Vector2 MeasureText(string text, float? fontSize = null)
    {
        return _textRenderer.MeasureText(text, fontSize);
    }

    public Vector2 MeasureText(string text, TextRenderOptions options)
    {
        return _textRenderer.MeasureTextWithOptions(text, options);
    }

    public TextMetrics? GetTextMetrics(TextRenderOptions options)
    {
        return _textRenderer.GetTextMetrics(options);
    }

    public void SetDefaultFont(IFont? font)
    {
        _textRenderer.SetDefaultFont(font);
    }

    private void RenderTextRuns(IReadOnlyList<TextRun> runs, float x, float y, TextRenderOptions options)
    {
        if (runs.Count == 0)
            return;

        if (!_textRenderer.Shaper.CanDraw || _textRenderer.DefaultFont == null)
        {
            if (!_textUnavailableWarningLogged)
            {
                _logger.LogWarning("Text cannot be drawn because no default font or GPU text engine is available");
                _textUnavailableWarningLogged = true;
            }

            return;
        }

        var lines = _textRenderer.LayoutForDraw(runs, options.MaxWidth, options.LineSpacing);
        if (lines.Count == 0)
            return;

        float startY = y;
        float maxY = float.PositiveInfinity;

        if (options.MaxHeight.HasValue)
        {
            float visibleHeight = Math.Min(TextLayout.TotalHeight(lines), options.MaxHeight.Value);
            startY = options.VerticalAlign switch
            {
                VerticalAlignment.Middle => y + (options.MaxHeight.Value - visibleHeight) / 2,
                VerticalAlignment.Bottom => y + options.MaxHeight.Value - visibleHeight,
                _ => y
            };
            maxY = y + options.MaxHeight.Value;
        }

        if (options.ShadowOffset.HasValue)
            DrawTextSilhouette(lines, runs, x, startY, maxY, options, options.ShadowOffset.Value, options.ShadowColor);

        if (options.OutlineThickness > 0f)
        {
            Span<Vector2> ring = stackalloc Vector2[MaxOutlineSamples];
            int count = FillOutlineOffsets(options.OutlineThickness, ring);
            for (int i = 0; i < count; i++)
                DrawTextLines(lines, runs, x, startY, maxY, options, ring[i], options.OutlineColor);
        }

        DrawTextLines(lines, runs, x, startY, maxY, options, Vector2.Zero, null);
    }

    internal const int MaxOutlineSamples = 24;

    /// <summary>
    /// Fills <paramref name="offsets"/> with the sample positions used to stamp an outline: an outer ring at
    /// the outline thickness and, for thick outlines, an inner ring that closes gaps between the outer samples.
    /// </summary>
    internal static int FillOutlineOffsets(float thickness, Span<Vector2> offsets)
    {
        if (thickness <= 0f)
            return 0;

        int outer = thickness <= 1.5f ? 8 : 16;
        int count = 0;

        for (int i = 0; i < outer; i++)
        {
            float angle = MathF.Tau * i / outer;
            offsets[count++] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * thickness;
        }

        if (thickness > 2.5f)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = MathF.Tau * (i + 0.5f) / 8;
                offsets[count++] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (thickness * 0.5f);
            }
        }

        return count;
    }

    private void DrawTextSilhouette(
        List<LayoutLine> lines,
        IReadOnlyList<TextRun> runs,
        float x,
        float startY,
        float maxY,
        TextRenderOptions options,
        Vector2 offset,
        Color color)
    {
        if (options.OutlineThickness > 0f)
        {
            Span<Vector2> ring = stackalloc Vector2[MaxOutlineSamples];
            int count = FillOutlineOffsets(options.OutlineThickness, ring);
            for (int i = 0; i < count; i++)
                DrawTextLines(lines, runs, x, startY, maxY, options, offset + ring[i], color);
        }

        DrawTextLines(lines, runs, x, startY, maxY, options, offset, color);
    }

    private void DrawTextLines(
        List<LayoutLine> lines,
        IReadOnlyList<TextRun> runs,
        float x,
        float startY,
        float maxY,
        TextRenderOptions options,
        Vector2 offset,
        Color? colorOverride)
    {
        float top = startY;

        foreach (var line in lines)
        {
            if (top + line.Height > maxY)
                return;

            float lineX = x;
            if (options.MaxWidth.HasValue)
            {
                lineX += options.HorizontalAlign switch
                {
                    TextAlignment.Center => (options.MaxWidth.Value - line.Width) / 2,
                    TextAlignment.Right => options.MaxWidth.Value - line.Width,
                    _ => 0f
                };
            }

            foreach (var segment in line.Segments)
            {
                var run = runs[segment.RunIndex];
                var stack = _textRenderer.GetStack(run);
                if (stack == null)
                    continue;

                var color = colorOverride ?? run.Color;
                float segmentX = lineX + segment.X + offset.X;
                float segmentTop = top + offset.Y;
                float baselineShift = line.Ascent - stack.Ascent;

                var rasterStack = stack;
                float rasterScale = 1f;
                if (_textRasterScale != 1f && _textRenderer.GetStack(run, _textRasterScale) is { } scaledStack)
                {
                    rasterStack = scaledStack;
                    rasterScale = _textRasterScale;
                }

                DrawShapedText(
                    rasterStack,
                    rasterScale,
                    run.Text.AsSpan(segment.Start, segment.Length),
                    segmentX,
                    segmentTop + baselineShift,
                    color,
                    colorOverride.HasValue);

                if ((run.Style & (TextStyle.Underline | TextStyle.Strikethrough)) != 0)
                    DrawDecorations(run.Style, segmentX, segmentX + segment.Width, segmentTop, line.Height, color);
            }

            top += line.Height;
        }
    }

    // Layout and measurement always use the unscaled stack, so text lays out the same at any window
    // size. The glyph bitmaps come from a stack rasterized at rasterScale and are drawn at 1 / rasterScale
    // so that, once the UI transform scales them back up, each glyph pixel lands on one output pixel.
    private void DrawShapedText(FontStack stack, float rasterScale, ReadOnlySpan<char> text, float x, float y, Color color, bool tintColorGlyphs)
    {
        _glyphQuads.Clear();
        if (!_textRenderer.Shaper.TryGetQuads(stack, text, _glyphQuads))
            return;

        float originX = _batchRenderer.SnapX(x);
        float originY = _batchRenderer.SnapY(y);
        float inverseScale = 1f / rasterScale;
        var colorGlyphTint = tintColorGlyphs ? color : new Color(255, 255, 255, color.A);

        foreach (var quad in _glyphQuads)
        {
            float quadX = originX + quad.X * inverseScale;
            float quadY = originY + quad.Y * inverseScale;
            float quadWidth = quad.Width * inverseScale;
            float quadHeight = quad.Height * inverseScale;

            if (quad.IsColor)
            {
                _batchRenderer.DrawTexturedQuad(
                    quad.Texture,
                    TextureScaleMode.Linear,
                    quadX, quadY,
                    quadWidth, quadHeight,
                    colorGlyphTint,
                    quad.U1, quad.V1, quad.U2, quad.V2,
                    onFlushNeeded: _flushBatchAction);
            }
            else
            {
                _batchRenderer.DrawFontGlyph(
                    quad.Texture,
                    TextureScaleMode.Linear,
                    quadX, quadY,
                    quadWidth, quadHeight,
                    color,
                    quad.U1, quad.V1, quad.U2, quad.V2,
                    onFlushNeeded: _flushBatchAction);
            }
        }
    }

    private void DrawDecorations(TextStyle style, float x1, float x2, float top, float lineHeight, Color color)
    {
        if (x2 <= x1)
            return;

        if ((style & TextStyle.Underline) != 0)
        {
            float underlineY = top + lineHeight - 2;
            DrawLine(x1, underlineY, x2, underlineY, color, 1f);
        }

        if ((style & TextStyle.Strikethrough) != 0)
        {
            float strikeY = top + lineHeight / 2;
            DrawLine(x1, strikeY, x2, strikeY, color, 1f);
        }
    }
}
