using Brine2D.UI;
using FluentAssertions;

namespace Brine2D.Tests.UI;

public class TextElementsTests
{
    private const string Emoji = "\U0001F600";
    private const string Family = "\U0001F468\u200D\U0001F469\u200D\U0001F467";
    private const string AcuteE = "e\u0301";

    [Fact]
    public void Count_CountsUserPerceivedCharacters()
    {
        TextElements.Count("a" + Emoji + AcuteE).Should().Be(3);
    }

    [Fact]
    public void Count_EmptyString_IsZero()
    {
        TextElements.Count(string.Empty).Should().Be(0);
    }

    [Fact]
    public void Count_ZwjSequence_IsOneElement()
    {
        TextElements.Count(Family).Should().Be(1);
    }

    [Fact]
    public void Count_CrLf_IsOneElement()
    {
        TextElements.Count("\r\n").Should().Be(1);
    }

    [Fact]
    public void GetBoundaries_IncludesStartsAndLength()
    {
        TextElements.GetBoundaries("a" + Emoji + "b").Should().Equal(0, 1, 3, 4);
    }

    [Fact]
    public void GetBoundaries_EmptyString_ReturnsZero()
    {
        TextElements.GetBoundaries(string.Empty).Should().Equal(0);
    }

    [Fact]
    public void Next_OverSurrogatePair_SkipsBothUnits()
    {
        TextElements.Next("a" + Emoji + "b", 1).Should().Be(3);
    }

    [Fact]
    public void Next_AtEnd_StaysAtEnd()
    {
        TextElements.Next("ab", 2).Should().Be(2);
    }

    [Fact]
    public void Next_OverCombiningSequence_SkipsWholeSequence()
    {
        TextElements.Next(AcuteE + "x", 0).Should().Be(2);
    }

    [Fact]
    public void Previous_OverSurrogatePair_SkipsBothUnits()
    {
        TextElements.Previous("a" + Emoji + "b", 3).Should().Be(1);
    }

    [Fact]
    public void Previous_AtStart_StaysAtStart()
    {
        TextElements.Previous("ab", 0).Should().Be(0);
    }

    [Fact]
    public void Previous_OverZwjSequence_MovesToItsStart()
    {
        TextElements.Previous("x" + Family, 1 + Family.Length).Should().Be(1);
    }

    [Fact]
    public void Previous_IndexPastEnd_IsClamped()
    {
        TextElements.Previous("ab", 50).Should().Be(1);
    }

    [Fact]
    public void Snap_InsideSurrogatePair_MovesToStart()
    {
        TextElements.Snap("a" + Emoji, 2).Should().Be(1);
    }

    [Fact]
    public void Snap_OnBoundary_IsUnchanged()
    {
        TextElements.Snap("a" + Emoji + "b", 3).Should().Be(3);
    }

    [Fact]
    public void Snap_ClampsToTextRange()
    {
        TextElements.Snap("abc", -4).Should().Be(0);
        TextElements.Snap("abc", 99).Should().Be(3);
    }

    [Fact]
    public void Snap_InsideCombiningSequence_MovesToBaseCharacter()
    {
        TextElements.Snap("x" + AcuteE, 2).Should().Be(1);
    }
}
