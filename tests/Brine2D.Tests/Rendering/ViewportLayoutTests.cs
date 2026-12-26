using System.Numerics;
using Brine2D.Rendering;
using FluentAssertions;

namespace Brine2D.Tests.Rendering;

public class ViewportLayoutTests
{
    [Fact]
    public void Compute_WithNonPositiveDesign_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ViewportLayout.Compute(0, 720, 1920, 1080, ViewportScaleMode.Fit));
        Assert.Throws<ArgumentOutOfRangeException>(() => ViewportLayout.Compute(1280, -1, 1920, 1080, ViewportScaleMode.Fit));
    }

    [Fact]
    public void Fit_WithMatchingAspect_FillsOutput()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1080, ViewportScaleMode.Fit);

        layout.Destination.X.Should().Be(0);
        layout.Destination.Y.Should().Be(0);
        layout.Destination.Width.Should().Be(1920);
        layout.Destination.Height.Should().Be(1080);
        layout.Source.Width.Should().Be(1280);
        layout.Source.Height.Should().Be(720);
    }

    [Fact]
    public void Fit_WithTallerOutput_LetterboxesTopAndBottom()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        layout.Destination.X.Should().Be(0);
        layout.Destination.Y.Should().Be(60);
        layout.Destination.Width.Should().Be(1920);
        layout.Destination.Height.Should().Be(1080);
    }

    [Fact]
    public void Fit_WithWiderOutput_PillarboxesLeftAndRight()
    {
        var layout = ViewportLayout.Compute(800, 600, 1920, 1080, ViewportScaleMode.Fit);

        layout.Destination.X.Should().Be(240);
        layout.Destination.Y.Should().Be(0);
        layout.Destination.Width.Should().Be(1440);
        layout.Destination.Height.Should().Be(1080);
    }

    [Fact]
    public void IntegerFit_UsesLargestWholeMultiple()
    {
        var layout = ViewportLayout.Compute(1280, 720, 2560, 1500, ViewportScaleMode.IntegerFit);

        layout.Destination.X.Should().Be(0);
        layout.Destination.Y.Should().Be(30);
        layout.Destination.Width.Should().Be(2560);
        layout.Destination.Height.Should().Be(1440);
        layout.Scale.Should().Be(new Vector2(2f, 2f));
    }

    [Fact]
    public void IntegerFit_WithOutputSmallerThanDesign_FallsBackToFit()
    {
        var layout = ViewportLayout.Compute(1280, 720, 640, 360, ViewportScaleMode.IntegerFit);

        layout.Destination.Width.Should().Be(640);
        layout.Destination.Height.Should().Be(360);
    }

    [Fact]
    public void Stretch_FillsOutputIgnoringAspect()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1000, 1000, ViewportScaleMode.Stretch);

        layout.Destination.X.Should().Be(0);
        layout.Destination.Y.Should().Be(0);
        layout.Destination.Width.Should().Be(1000);
        layout.Destination.Height.Should().Be(1000);
        layout.Source.Width.Should().Be(1280);
        layout.OutputToDesign(new Vector2(500f, 500f)).Should().Be(new Vector2(640f, 360f));
    }

    [Fact]
    public void Fill_CropsSourceAndFillsOutput()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1000, 1000, ViewportScaleMode.Fill);

        layout.Destination.Width.Should().Be(1000);
        layout.Destination.Height.Should().Be(1000);
        layout.Source.X.Should().Be(280);
        layout.Source.Y.Should().Be(0);
        layout.Source.Width.Should().Be(720);
        layout.Source.Height.Should().Be(720);
        layout.OutputToDesign(new Vector2(500f, 500f)).Should().Be(new Vector2(640f, 360f));
        layout.OutputToDesign(Vector2.Zero).Should().Be(new Vector2(280f, 0f));
    }

    [Fact]
    public void Compute_WithDegenerateOutput_IsInvalidAndConvertsUnchanged()
    {
        var layout = ViewportLayout.Compute(1280, 720, 0, 0, ViewportScaleMode.Fit);

        layout.IsValid.Should().BeFalse();
        layout.Scale.Should().Be(Vector2.One);
        layout.OutputToDesign(new Vector2(12f, 34f)).Should().Be(new Vector2(12f, 34f));
        layout.DesignToOutput(new Vector2(12f, 34f)).Should().Be(new Vector2(12f, 34f));
        layout.OutputToDesignDelta(new Vector2(1f, 2f)).Should().Be(new Vector2(1f, 2f));
        layout.ContainsOutputPosition(new Vector2(1f, 1f)).Should().BeFalse();
    }

    [Fact]
    public void VisibleDesignBounds_WithLetterbox_ExtendsPastDesignIntoBars()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        var bounds = layout.VisibleDesignBounds;

        bounds.X.Should().BeApproximately(0f, 0.001f);
        bounds.Y.Should().BeApproximately(-40f, 0.001f);
        bounds.Width.Should().BeApproximately(1280f, 0.001f);
        bounds.Height.Should().BeApproximately(800f, 0.001f);
    }

    [Fact]
    public void VisibleDesignBounds_WithPillarbox_ExtendsPastDesignHorizontally()
    {
        var layout = ViewportLayout.Compute(800, 600, 1920, 1080, ViewportScaleMode.Fit);

        var bounds = layout.VisibleDesignBounds;

        bounds.X.Should().BeLessThan(0f);
        bounds.Right.Should().BeGreaterThan(800f);
        bounds.Y.Should().BeApproximately(0f, 0.001f);
        bounds.Height.Should().BeApproximately(600f, 0.001f);
    }

    [Theory]
    [InlineData(ViewportScaleMode.Fit, 1920, 1080)]
    [InlineData(ViewportScaleMode.Stretch, 1000, 1000)]
    public void VisibleDesignBounds_WhenWholeDesignIsShown_EqualsDesignRectangle(ViewportScaleMode mode, int outputWidth, int outputHeight)
    {
        var layout = ViewportLayout.Compute(1280, 720, outputWidth, outputHeight, mode);

        var bounds = layout.VisibleDesignBounds;

        bounds.X.Should().BeApproximately(0f, 0.001f);
        bounds.Y.Should().BeApproximately(0f, 0.001f);
        bounds.Width.Should().BeApproximately(1280f, 0.001f);
        bounds.Height.Should().BeApproximately(720f, 0.001f);
    }

    [Fact]
    public void VisibleDesignBounds_WithFill_IsTheCroppedSource()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1000, 1000, ViewportScaleMode.Fill);

        var bounds = layout.VisibleDesignBounds;

        bounds.X.Should().BeApproximately(280f, 0.001f);
        bounds.Y.Should().BeApproximately(0f, 0.001f);
        bounds.Width.Should().BeApproximately(720f, 0.001f);
        bounds.Height.Should().BeApproximately(720f, 0.001f);
    }

    [Fact]
    public void VisibleDesignBounds_WithInvalidLayout_FallsBackToDesignRectangle()
    {
        var layout = ViewportLayout.Compute(1280, 720, 0, 0, ViewportScaleMode.Fit);

        var bounds = layout.VisibleDesignBounds;

        bounds.X.Should().Be(0f);
        bounds.Y.Should().Be(0f);
        bounds.Width.Should().Be(1280f);
        bounds.Height.Should().Be(720f);
    }

    [Fact]
    public void OutputToDesign_MapsLetterboxedCenterToDesignCenter()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        layout.OutputToDesign(new Vector2(960f, 600f)).Should().Be(new Vector2(640f, 360f));
        layout.OutputToDesign(new Vector2(0f, 60f)).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void OutputToDesign_OverBars_ReturnsPositionOutsideDesign()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        layout.OutputToDesign(new Vector2(100f, 10f)).Y.Should().BeLessThan(0f);
    }

    [Fact]
    public void OutputToDesignDelta_IgnoresBarOffsetAndAppliesScale()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        layout.OutputToDesignDelta(new Vector2(3f, 3f)).Should().Be(new Vector2(2f, 2f));
    }

    [Fact]
    public void ContainsOutputPosition_DistinguishesGameAreaFromBars()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        layout.ContainsOutputPosition(new Vector2(960f, 600f)).Should().BeTrue();
        layout.ContainsOutputPosition(new Vector2(10f, 10f)).Should().BeFalse();
        layout.ContainsOutputPosition(new Vector2(10f, 1140f)).Should().BeFalse();
    }

    [Theory]
    [InlineData(ViewportScaleMode.Fit, 1920, 1200)]
    [InlineData(ViewportScaleMode.Fit, 800, 1000)]
    [InlineData(ViewportScaleMode.IntegerFit, 2700, 1500)]
    [InlineData(ViewportScaleMode.Stretch, 1000, 1000)]
    [InlineData(ViewportScaleMode.Fill, 1000, 1000)]
    public void DesignToOutput_IsInverseOfOutputToDesign(ViewportScaleMode mode, int outputWidth, int outputHeight)
    {
        var layout = ViewportLayout.Compute(1280, 720, outputWidth, outputHeight, mode);
        var output = new Vector2(outputWidth * 0.4f, outputHeight * 0.6f);

        var roundTrip = layout.DesignToOutput(layout.OutputToDesign(output));

        roundTrip.X.Should().BeApproximately(output.X, 0.01f);
        roundTrip.Y.Should().BeApproximately(output.Y, 0.01f);
    }
}
