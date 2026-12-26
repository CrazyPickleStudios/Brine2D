using Brine2D.Rendering.Text;

namespace Brine2D.Tests.Rendering;

public sealed class TextLayoutTests
{
    private sealed class FixedWidthMeasurer : ITextMeasurer
    {
        public float MeasureWidth(ReadOnlySpan<char> text, in TextRun run) => text.Length * run.FontSize!.Value / 2f;

        public float GetHeight(in TextRun run) => run.FontSize!.Value;

        public float GetAscent(in TextRun run) => run.FontSize!.Value * 0.8f;
    }

    private static readonly ITextMeasurer Measurer = new FixedWidthMeasurer();

    private static List<LayoutLine> Layout(float? maxWidth, params TextRun[] runs) =>
        TextLayout.Build(runs, maxWidth, 1f, Measurer);

    private static TextRun Run(string text, float size = 10f) => new() { Text = text, FontSize = size };

    private static string[] LineTexts(List<LayoutLine> lines, params TextRun[] runs) =>
        lines.Select(line => string.Concat(line.Segments.Select(s => runs[s.RunIndex].Text.Substring(s.Start, s.Length))))
            .ToArray();

    [Fact]
    public void NoRuns_ProducesNoLines()
    {
        Assert.Empty(Layout(null));
    }

    [Fact]
    public void EmptyRunText_ProducesNoLines()
    {
        Assert.Empty(Layout(null, Run("")));
    }

    [Fact]
    public void SingleLine_WithoutMaxWidth_IsNotWrapped()
    {
        var run = Run("hello world, this is long");

        var lines = Layout(null, run);

        var line = Assert.Single(lines);
        Assert.Equal(25 * 5f, line.Width);
        Assert.Equal(10f, line.Height);
    }

    [Fact]
    public void HardNewlines_SplitLines_AndTrailingNewlineAddsEmptyLine()
    {
        var run = Run("a\nbb\n");

        var lines = Layout(null, run);

        Assert.Equal(3, lines.Count);
        Assert.Equal(new[] { "a", "bb", "" }, LineTexts(lines, run));
        Assert.Equal(10f, lines[2].Height);
    }

    [Fact]
    public void CarriageReturnLineFeed_IsTreatedAsSingleNewline()
    {
        var run = Run("a\r\nb");

        var lines = Layout(null, run);

        Assert.Equal(new[] { "a", "b" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_BreaksAtSpaces_AndTrimsTrailingSpace()
    {
        var run = Run("aaa bbb ccc");

        var lines = Layout(20f, run);

        Assert.Equal(new[] { "aaa", "bbb", "ccc" }, LineTexts(lines, run));
        Assert.All(lines, line => Assert.Equal(15f, line.Width));
    }

    [Fact]
    public void Wrapping_KeepsWordsTogetherWhenTheyFit()
    {
        var run = Run("aa bb cc dd");

        var lines = Layout(30f, run);

        Assert.Equal(new[] { "aa bb", "cc dd" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_BreaksBetweenIdeographs()
    {
        var run = Run("\u4F60\u597D\u4E16\u754C");

        var lines = Layout(10f, run);

        Assert.Equal(new[] { "\u4F60\u597D", "\u4E16\u754C" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_SplitsAWordLongerThanTheLine()
    {
        var run = Run("abcdefghij");

        var lines = Layout(20f, run);

        Assert.Equal(new[] { "abcd", "efgh", "ij" }, LineTexts(lines, run));
        Assert.All(lines, line => Assert.True(line.Width <= 20f));
    }

    [Fact]
    public void Wrapping_NeverSplitsASurrogatePair()
    {
        var run = Run("\U0001F600\U0001F600");

        var lines = Layout(12f, run);

        Assert.Equal(new[] { "\U0001F600", "\U0001F600" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_AlwaysPlacesAtLeastOneCharacterPerLine()
    {
        var run = Run("abc");

        var lines = Layout(1f, run);

        Assert.Equal(new[] { "a", "b", "c" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_NewlineRightAfterASplitPiece_DoesNotAddABlankLine()
    {
        var run = Run("abc\ndef");

        var lines = Layout(1f, run);

        Assert.Equal(new[] { "a", "b", "c", "d", "e", "f" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_TrailingNewlineAfterASplitPiece_StillAddsTheEmptyLastLine()
    {
        var run = Run("ab\n");

        var lines = Layout(1f, run);

        Assert.Equal(new[] { "a", "b", "" }, LineTexts(lines, run));
    }

    [Fact]
    public void Wrapping_ContinuesAcrossRunBoundaries()
    {
        var first = Run("aaa ");
        var second = Run("bbb");

        var lines = Layout(20f, first, second);

        Assert.Equal(2, lines.Count);
        Assert.Equal(new[] { "aaa", "bbb" }, LineTexts(lines, first, second));
    }

    [Fact]
    public void MultipleRuns_ShareALine_WithSegmentOffsets()
    {
        var first = Run("Hello ", 10f);
        var second = Run("world", 20f);

        var lines = Layout(null, first, second);

        var line = Assert.Single(lines);
        Assert.Equal(2, line.Segments.Count);
        Assert.Equal(0f, line.Segments[0].X);
        Assert.Equal(30f, line.Segments[1].X);
        Assert.Equal(30f + 50f, line.Width);
        Assert.Equal(20f, line.Height);
        Assert.Equal(16f, line.Ascent);
    }

    [Fact]
    public void LineHeight_AppliesLineSpacing()
    {
        var lines = TextLayout.Build(new[] { Run("a\nb", 10f) }, null, 1.5f, Measurer);

        Assert.Equal(2, lines.Count);
        Assert.Equal(15f, lines[0].Height);
        Assert.Equal(30f, TextLayout.TotalHeight(lines));
    }

    [Fact]
    public void EmptyLines_TakeTheirHeightFromTheRunThatContainsThem()
    {
        var lines = Layout(null, Run("a\n\n\nb", 20f));

        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Equal(20f, line.Height));
    }

    [Fact]
    public void WidestLine_ReturnsTheLongestLineWidth()
    {
        var lines = Layout(null, Run("a\nbbbb\ncc"));

        Assert.Equal(20f, TextLayout.WidestLine(lines));
    }

    [Fact]
    public void Build_WithScratch_ProducesTheSameLayoutAsWithout()
    {
        var runs = new[] { Run("alpha beta gamma\ndelta ", 10f), Run("epsilon zeta eta", 20f) };

        var expected = TextLayout.Build(runs, 120f, 1.25f, Measurer);
        var actual = TextLayout.Build(runs, 120f, 1.25f, Measurer, new TextLayoutScratch());

        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Width, actual[i].Width);
            Assert.Equal(expected[i].Height, actual[i].Height);
            Assert.Equal(expected[i].Ascent, actual[i].Ascent);
            Assert.Equal(expected[i].Segments, actual[i].Segments);
        }
    }

    [Fact]
    public void Build_WithScratch_ReusedForASmallerLayout_DropsTheEarlierLines()
    {
        var scratch = new TextLayoutScratch();
        TextLayout.Build(new[] { Run("a\nb\nc", 10f) }, null, 1f, Measurer, scratch);

        var run = Run("only", 10f);
        var lines = TextLayout.Build(new[] { run }, null, 1f, Measurer, scratch);

        var line = Assert.Single(lines);
        var segment = Assert.Single(line.Segments);
        Assert.Equal(new LayoutSegment(0, 0, 4, 0f, 20f), segment);
        Assert.Equal(20f, line.Width);
    }

    [Fact]
    public void Build_WithScratch_ReusedForEmptyRuns_ProducesNoLines()
    {
        var scratch = new TextLayoutScratch();
        TextLayout.Build(new[] { Run("text", 10f) }, null, 1f, Measurer, scratch);

        Assert.Empty(TextLayout.Build(Array.Empty<TextRun>(), null, 1f, Measurer, scratch));
    }

    [Fact]
    public void Build_WithScratch_ReusesTheSameListAndLineObjects()
    {
        var scratch = new TextLayoutScratch();
        var runs = new[] { Run("one\ntwo", 10f) };

        var first = TextLayout.Build(runs, null, 1f, Measurer, scratch);
        var firstLine = first[0];
        var second = TextLayout.Build(runs, null, 1f, Measurer, scratch);

        Assert.Same(first, second);
        Assert.Same(firstLine, second[0]);
    }

    [Fact]
    public void Build_WithoutScratch_ReturnsIndependentResults()
    {
        var runs = new[] { Run("one\ntwo", 10f) };

        var first = TextLayout.Build(runs, null, 1f, Measurer);
        var second = TextLayout.Build(runs, null, 1f, Measurer);

        Assert.NotSame(first, second);
        Assert.NotSame(first[0], second[0]);
    }
}
