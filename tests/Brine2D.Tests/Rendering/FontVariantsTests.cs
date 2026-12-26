using Brine2D.Rendering;
using Brine2D.Rendering.Text;

namespace Brine2D.Tests.Rendering;

public sealed class FontVariantsTests
{
    private const nint Primary = 1;
    private const nint Bold = 2;
    private const nint Italic = 3;
    private const nint BoldItalic = 4;

    private static readonly FontVariants All = new(Bold, Italic, BoldItalic);

    [Theory]
    [InlineData(TextStyle.Normal)]
    [InlineData(TextStyle.Underline)]
    [InlineData(TextStyle.Strikethrough)]
    public void Resolve_NormalOrDecorationOnly_UsesPrimaryWithoutSynthesis(TextStyle style)
    {
        var (face, synthetic) = All.Resolve(Primary, style);

        Assert.Equal(Primary, face);
        Assert.Equal(TextStyle.Normal, synthetic);
    }

    [Fact]
    public void Resolve_Bold_UsesBoldFace()
    {
        Assert.Equal((Bold, TextStyle.Normal), All.Resolve(Primary, TextStyle.Bold));
    }

    [Fact]
    public void Resolve_Italic_UsesItalicFace()
    {
        Assert.Equal((Italic, TextStyle.Normal), All.Resolve(Primary, TextStyle.Italic));
    }

    [Fact]
    public void Resolve_BoldItalic_UsesBoldItalicFace()
    {
        Assert.Equal((BoldItalic, TextStyle.Normal), All.Resolve(Primary, TextStyle.Bold | TextStyle.Italic));
    }

    [Fact]
    public void Resolve_BoldItalicWithoutThatFace_PrefersBoldAndSynthesizesItalic()
    {
        var variants = new FontVariants(Bold, Italic, 0);

        Assert.Equal((Bold, TextStyle.Italic), variants.Resolve(Primary, TextStyle.Bold | TextStyle.Italic));
    }

    [Fact]
    public void Resolve_BoldItalicWithOnlyItalicFace_SynthesizesBold()
    {
        var variants = new FontVariants(0, Italic, 0);

        Assert.Equal((Italic, TextStyle.Bold), variants.Resolve(Primary, TextStyle.Bold | TextStyle.Italic));
    }

    [Theory]
    [InlineData(TextStyle.Bold)]
    [InlineData(TextStyle.Italic)]
    [InlineData(TextStyle.Bold | TextStyle.Italic)]
    public void Resolve_NoFaces_UsesPrimaryAndSynthesizesTheWholeStyle(TextStyle style)
    {
        var (face, synthetic) = FontVariants.None.Resolve(Primary, style);

        Assert.Equal(Primary, face);
        Assert.Equal(style, synthetic);
    }

    [Fact]
    public void Resolve_IgnoresDecorationFlagsWhenPickingAFace()
    {
        var (face, synthetic) = All.Resolve(Primary, TextStyle.Bold | TextStyle.Underline);

        Assert.Equal(Bold, face);
        Assert.Equal(TextStyle.Normal, synthetic);
    }
}
