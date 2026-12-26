using Brine2D.Rendering.Text;

namespace Brine2D.Tests.Rendering;

public class ScriptItemizerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("Hello, world! 123")]
    [InlineData("Latin Ελληνικά Кириллица 你好 こんにちは 안녕 📦")]
    public void Itemize_NoComplexScript_ReturnsNull(string text)
    {
        Assert.Null(ScriptItemizer.Itemize(text));
    }

    [Theory]
    [InlineData("Hindi: नमस्ते दुनिया", new[] { "Hindi: ", "नमस्ते दुनिया" })]
    [InlineData("नमस्ते world", new[] { "नमस्ते ", "world" })]
    [InlineData("123 नमस्ते", new[] { "123 नमस्ते" })]
    [InlineData("Thai: สวัสดี!", new[] { "Thai: ", "สวัสดี!" })]
    [InlineData("שלום עולם", new[] { "עולם", " ", "שלום" })]
    [InlineData("Say: שלום עולם", new[] { "Say: ", "עולם", " ", "שלום" })]
    [InlineData("A שלום مرحبا B", new[] { "A ", "مرحبا", " ", "שלום", " B" })]
    [InlineData("A שלום 5 עולם", new[] { "A ", "עולם", " ", "5", " ", "שלום" })]
    [InlineData("\u0645\u0631\u062D\u0628\u0627 123", new[] { "123", " ", "\u0645\u0631\u062D\u0628\u0627" })]
    // Known simplification: the full Unicode rules would place the number left of the Arabic word here.
    [InlineData("Arabic: \u0645\u0631\u062D\u0628\u0627 123", new[] { "Arabic: ", "\u0645\u0631\u062D\u0628\u0627", " 123" })]
    [InlineData("שלום world!", new[] { "!", "world", " ", "שלום" })]
    public void Itemize_ReturnsRunsInScreenOrder(string text, string[] expected)
    {
        var runs = ScriptItemizer.Itemize(text);

        Assert.NotNull(runs);
        Assert.Equal(expected, runs.Select(run => text.Substring(run.Start, run.Length)));
    }

    [Theory]
    [InlineData("\u0661\u0662\u0663")]
    [InlineData("\u06F1\u06F2\u06F3")]
    [InlineData("\u0661\u0662\u0663 ")]
    [InlineData("\u0661\u0662\u0663 \u0928\u092E\u0938\u094D\u0924\u0947")]
    public void Itemize_RunLedByArabicIndicDigits_IsForcedLeftToRight(string text)
    {
        var runs = ScriptItemizer.Itemize(text);

        Assert.NotNull(runs);
        Assert.All(runs, run => Assert.True(run.ForceLeftToRight));
    }

    [Theory]
    [InlineData("x \u0661\u0662\u0663")]
    [InlineData("\u0928\u092E\u0938\u094D\u0924\u0947 \u0661\u0662\u0663")]
    public void Itemize_RunLedByALetter_IsNotForced(string text)
    {
        var runs = ScriptItemizer.Itemize(text);

        Assert.NotNull(runs);
        Assert.All(runs, run => Assert.False(run.ForceLeftToRight));
    }

    [Fact]
    public void Itemize_DigitsInRightToLeftText_AreForcedLeftToRight()
    {
        var runs = ScriptItemizer.Itemize("مرحبا ١٢٣");

        Assert.NotNull(runs);
        Assert.True(runs[0].ForceLeftToRight);
        Assert.False(runs[^1].ForceLeftToRight);
    }
}
