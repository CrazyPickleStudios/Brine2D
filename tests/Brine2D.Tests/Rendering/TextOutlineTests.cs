using System.Numerics;
using Brine2D.Rendering;

namespace Brine2D.Tests.Rendering;

public class TextOutlineTests
{
    private static Vector2[] Offsets(float thickness)
    {
        Span<Vector2> buffer = stackalloc Vector2[SDL3Renderer.MaxOutlineSamples];
        int count = SDL3Renderer.FillOutlineOffsets(thickness, buffer);
        return buffer[..count].ToArray();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-2f)]
    public void FillOutlineOffsets_NoThickness_ProducesNoSamples(float thickness)
    {
        Assert.Empty(Offsets(thickness));
    }

    [Theory]
    [InlineData(1f, 8)]
    [InlineData(2f, 16)]
    [InlineData(4f, 24)]
    [InlineData(50f, 24)]
    public void FillOutlineOffsets_UsesMoreSamplesForThickerOutlines(float thickness, int expected)
    {
        Assert.Equal(expected, Offsets(thickness).Length);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(4f)]
    public void FillOutlineOffsets_OuterRingSitsAtTheThickness(float thickness)
    {
        var offsets = Offsets(thickness);

        Assert.Contains(offsets, offset => MathF.Abs(offset.Length() - thickness) < 0.001f);
        Assert.All(offsets, offset => Assert.True(offset.Length() <= thickness + 0.001f));
    }

    [Fact]
    public void FillOutlineOffsets_SurroundsTheGlyphOnEverySide()
    {
        var offsets = Offsets(3f);

        Assert.Contains(offsets, o => o.X > 2.9f);
        Assert.Contains(offsets, o => o.X < -2.9f);
        Assert.Contains(offsets, o => o.Y > 2.9f);
        Assert.Contains(offsets, o => o.Y < -2.9f);
    }
}
