using System.Numerics;
using Brine2D.Rendering;
using FluentAssertions;

namespace Brine2D.Tests.Rendering;

public class RasterScaleSettlerTests
{
    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(1.01f, 1f)]
    [InlineData(0.985f, 1f)]
    [InlineData(1.5f, 1.5f)]
    [InlineData(2f, 2f)]
    [InlineData(1.51f, 1.5f)]
    [InlineData(0.01f, RasterScaleSettler.MinScale)]
    [InlineData(100f, RasterScaleSettler.MaxScale)]
    public void Quantize_RoundsClampsAndSnapsNearUnity(float input, float expected)
    {
        RasterScaleSettler.Quantize(new Vector2(input, input)).Should().Be(expected);
    }

    [Fact]
    public void Quantize_UsesLargerAxis()
    {
        RasterScaleSettler.Quantize(new Vector2(1.5f, 2f)).Should().Be(2f);
        RasterScaleSettler.Quantize(new Vector2(2f, 1.5f)).Should().Be(2f);
    }

    [Fact]
    public void Update_FirstCall_AdoptsScaleImmediately()
    {
        var settler = new RasterScaleSettler();

        settler.Update(new Vector2(2f, 2f)).Should().Be(2f);
        settler.Current.Should().Be(2f);
    }

    [Fact]
    public void Update_ChangedScale_HoldsPreviousUntilSteadyForSettleFrames()
    {
        var settler = new RasterScaleSettler();
        settler.Update(Vector2.One);

        for (int i = 1; i < RasterScaleSettler.SettleFrames; i++)
            settler.Update(new Vector2(2f, 2f)).Should().Be(1f, $"frame {i} is still settling");

        settler.Update(new Vector2(2f, 2f)).Should().Be(2f);
    }

    [Fact]
    public void Update_ChangingTargetEveryFrame_NeverAppliesNewScale()
    {
        var settler = new RasterScaleSettler();
        settler.Update(Vector2.One);

        for (int i = 0; i < RasterScaleSettler.SettleFrames * 4; i++)
        {
            float s = 1.25f + (i % 2 == 0 ? 0f : 0.25f);
            settler.Update(new Vector2(s, s)).Should().Be(1f);
        }
    }

    [Fact]
    public void Update_NewTargetMidSettle_RestartsCount()
    {
        var settler = new RasterScaleSettler();
        settler.Update(Vector2.One);

        for (int i = 0; i < RasterScaleSettler.SettleFrames - 1; i++)
            settler.Update(new Vector2(2f, 2f));

        settler.Update(new Vector2(3f, 3f)).Should().Be(1f);

        for (int i = 2; i < RasterScaleSettler.SettleFrames; i++)
            settler.Update(new Vector2(3f, 3f)).Should().Be(1f);

        settler.Update(new Vector2(3f, 3f)).Should().Be(3f);
    }

    [Fact]
    public void Update_ReturningToAppliedScale_CancelsPendingChange()
    {
        var settler = new RasterScaleSettler();
        settler.Update(Vector2.One);

        for (int i = 0; i < RasterScaleSettler.SettleFrames - 1; i++)
            settler.Update(new Vector2(2f, 2f));

        settler.Update(Vector2.One).Should().Be(1f);

        for (int i = 0; i < RasterScaleSettler.SettleFrames - 1; i++)
            settler.Update(new Vector2(2f, 2f)).Should().Be(1f);
    }

    [Fact]
    public void Update_JitterWithinSameQuantizedStep_DoesNotChangeScale()
    {
        var settler = new RasterScaleSettler();
        settler.Update(new Vector2(1.5f, 1.5f));

        for (int i = 0; i < 20; i++)
            settler.Update(new Vector2(1.5f + (i % 2) * 0.005f, 1.5f)).Should().Be(1.5f);
    }
}
