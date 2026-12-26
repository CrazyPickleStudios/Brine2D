using Brine2D.Rendering.Text;

namespace Brine2D.Tests.Rendering;

public class TextSegmenterTests
{
    [Theory]
    [InlineData("Hello world", 6)]
    [InlineData("Hello", 5)]
    [InlineData("Hello\nworld", 5)]
    [InlineData("   x", 1)]
    [InlineData("word. next", 6)]
    public void NextSegmentLength_LatinText_BreaksAfterSpaceAndBeforeNewline(string text, int expected)
    {
        Assert.Equal(expected, TextSegmenter.NextSegmentLength(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\nabc")]
    public void NextSegmentLength_EmptyOrStartingWithNewline_ReturnsZero(string text)
    {
        Assert.Equal(0, TextSegmenter.NextSegmentLength(text));
    }

    [Theory]
    [InlineData("\u4E16\u754C", 1)]
    [InlineData("\u3072\u3089\u304C\u306A", 1)]
    [InlineData("Hello\u4E16\u754C", 5)]
    [InlineData("\u4E16Hello", 1)]
    public void NextSegmentLength_Ideographs_AllowBreakBetweenCharacters(string text, int expected)
    {
        Assert.Equal(expected, TextSegmenter.NextSegmentLength(text));
    }

    [Theory]
    [InlineData("\u4E16\u3002\u754C", 2)]
    [InlineData("\u4E16!\u754C", 2)]
    [InlineData("\u30B3\u30FC\u30D2\u30FC", 2)]
    [InlineData("\u4E16\u300D\u3002\u754C", 3)]
    public void NextSegmentLength_ClosingPunctuation_StaysWithPreviousCharacter(string text, int expected)
    {
        Assert.Equal(expected, TextSegmenter.NextSegmentLength(text));
    }

    [Fact]
    public void NextSegmentLength_ClosingPunctuationAfterLatinWord_StaysWithWord()
    {
        Assert.Equal(6, TextSegmenter.NextSegmentLength("Hello\uFF0C\u4E16"));
    }

    [Theory]
    [InlineData("\uFF08\u4F60\u597D\uFF09", 2)]
    [InlineData("\u300C\u4F60", 2)]
    [InlineData("\u201C\u4F60\u597D", 2)]
    public void NextSegmentLength_OpeningBracket_StaysWithFollowingCharacter(string text, int expected)
    {
        Assert.Equal(expected, TextSegmenter.NextSegmentLength(text));
    }

    [Fact]
    public void NextSegmentLength_OpeningBracketAfterIdeograph_StartsNewSegment()
    {
        var text = "\u4E16\u754C\uFF08\u4F60";

        Assert.Equal(1, TextSegmenter.NextSegmentLength(text));
        Assert.Equal(1, TextSegmenter.NextSegmentLength(text.AsSpan(1)));
        Assert.Equal(2, TextSegmenter.NextSegmentLength(text.AsSpan(2)));
    }

    [Fact]
    public void NextSegmentLength_OpeningBracketAfterLatinWord_StartsNewSegment()
    {
        Assert.Equal(5, TextSegmenter.NextSegmentLength("Hello\uFF08\u4F60"));
    }

    [Fact]
    public void NextSegmentLength_IdeographOutsideBasicPlane_ConsumesBothSurrogates()
    {
        var text = char.ConvertFromUtf32(0x20000) + "a";

        Assert.Equal(2, TextSegmenter.NextSegmentLength(text));
    }

    [Fact]
    public void NextSegmentLength_Hangul_BreaksOnlyAtSpaces()
    {
        Assert.Equal(3, TextSegmenter.NextSegmentLength("\uC548\uB155 \uD558\uC138\uC694"));
    }

    [Theory]
    [InlineData("Hello \u4E16\u754C\uFF0C\u4F60\u597D\u3002 world\nnext line")]
    [InlineData("\uFF08\u4F60\u597D\uFF09\u300C\u4E16\u754C\u300D!!")]
    [InlineData("\uD83D")]
    [InlineData("a\uD83Db \uDE00")]
    public void NextSegmentLength_WalkingTheWholeText_AlwaysMakesProgressAndCoversEverything(string text)
    {
        var consumed = 0;
        var remaining = text.AsSpan();

        while (!remaining.IsEmpty)
        {
            if (remaining[0] == '\n')
            {
                remaining = remaining[1..];
                consumed++;
                continue;
            }

            var length = TextSegmenter.NextSegmentLength(remaining);

            Assert.InRange(length, 1, remaining.Length);
            consumed += length;
            remaining = remaining[length..];
        }

        Assert.Equal(text.Length, consumed);
    }

    [Theory]
    [InlineData(0x4E00, true)]
    [InlineData(0x9FFF, true)]
    [InlineData(0x3042, true)]
    [InlineData(0x30AB, true)]
    [InlineData(0x20000, true)]
    [InlineData('A', false)]
    [InlineData(0xAC00, false)]
    [InlineData(0x3002, false)]
    public void IsIdeographic_ClassifiesScripts(int codePoint, bool expected)
    {
        Assert.Equal(expected, TextSegmenter.IsIdeographic(codePoint));
    }
}
