using System.Numerics;
using Brine2D.Rendering;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brine2D.Tests.Rendering;

public class SDL3BatchRendererSnapGridTests
{
    private static SDL3BatchRenderer Create() =>
        new(NullLogger<SDL3BatchRenderer>.Instance, new RenderingOptions());

    [Fact]
    public void Snap_WithDefaultGrid_RoundsToWholeUnits()
    {
        var renderer = Create();

        renderer.SnapX(10.4f).Should().Be(10f);
        renderer.SnapY(10.6f).Should().Be(11f);
    }

    [Fact]
    public void Snap_WithScaledGrid_LandsOnWholeOutputPixels()
    {
        var renderer = Create();
        var scale = new Vector2(1.5f, 1.5f);
        var offset = new Vector2(0f, 60f);
        renderer.SetSnapGrid(scale, offset);

        for (float x = 0f; x < 20f; x += 0.37f)
        {
            float outputX = renderer.SnapX(x) * scale.X + offset.X;
            float outputY = renderer.SnapY(x) * scale.Y + offset.Y;

            outputX.Should().BeApproximately(MathF.Round(outputX), 0.001f);
            outputY.Should().BeApproximately(MathF.Round(outputY), 0.001f);
        }
    }

    [Fact]
    public void Snap_WithScaledGrid_MovesAtMostHalfAnOutputPixel()
    {
        var renderer = Create();
        renderer.SetSnapGrid(new Vector2(2f, 2f), Vector2.Zero);

        renderer.SnapX(10.2f).Should().BeApproximately(10f, 0.0001f);
        renderer.SnapX(10.3f).Should().BeApproximately(10.5f, 0.0001f);
    }

    [Fact]
    public void ResetSnapGrid_RestoresWholeUnitRounding()
    {
        var renderer = Create();
        renderer.SetSnapGrid(new Vector2(2f, 2f), Vector2.Zero);

        renderer.ResetSnapGrid();

        renderer.SnapX(10.3f).Should().Be(10f);
    }
}
