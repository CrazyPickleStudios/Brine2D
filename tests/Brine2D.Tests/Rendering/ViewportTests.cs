using System.Numerics;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL.PostProcessing;
using FluentAssertions;

namespace Brine2D.Tests.Rendering;

public class ViewportTests
{
    private static Viewport CreateFixed(int windowWidth = 1920, int windowHeight = 1200) =>
        new(new LetterboxDesignResolution(1280, 720), windowWidth, windowHeight);

    [Fact]
    public void WithoutFixedResolution_ConversionsAreIdentity()
    {
        var viewport = new Viewport(null, 800, 600);

        viewport.IsFixedResolution.Should().BeFalse();
        viewport.WindowToDesign(new Vector2(10f, 20f)).Should().Be(new Vector2(10f, 20f));
        viewport.DesignToWindow(new Vector2(10f, 20f)).Should().Be(new Vector2(10f, 20f));
        viewport.WindowToDesignDelta(new Vector2(3f, 4f)).Should().Be(new Vector2(3f, 4f));
        viewport.TryWindowToDesign(new Vector2(-5f, 9000f), out var design).Should().BeTrue();
        design.Should().Be(new Vector2(-5f, 9000f));
    }

    [Fact]
    public void WithoutFixedResolution_DesignSizeTracksWindow()
    {
        var viewport = new Viewport(null, 800, 600);

        viewport.Update(1024, 768, 1024, 768);

        viewport.DesignWidth.Should().Be(1024);
        viewport.DesignHeight.Should().Be(768);
        viewport.DesignSize.Should().Be(new Vector2(1024f, 768f));
    }

    [Fact]
    public void FixedResolution_ReportsDesignSizeRegardlessOfWindow()
    {
        var viewport = CreateFixed();

        viewport.Update(800, 600, 800, 600);

        viewport.IsFixedResolution.Should().BeTrue();
        viewport.DesignSize.Should().Be(new Vector2(1280f, 720f));
    }

    [Fact]
    public void FixedResolution_UsesConfiguredScaleModeAndFilterInitially()
    {
        var resolution = new LetterboxDesignResolution(1280, 720)
        {
            ScaleMode = ViewportScaleMode.IntegerFit,
            ScaleFilter = ViewportScaleFilter.Nearest
        };

        var viewport = new Viewport(resolution, 1920, 1080);

        viewport.ScaleMode.Should().Be(ViewportScaleMode.IntegerFit);
        viewport.ScaleFilter.Should().Be(ViewportScaleFilter.Nearest);
    }

    [Fact]
    public void WindowToDesign_MapsThroughLetterboxLayout()
    {
        var viewport = CreateFixed();

        viewport.WindowToDesign(new Vector2(960f, 600f)).Should().Be(new Vector2(640f, 360f));
        viewport.WindowToDesign(new Vector2(0f, 60f)).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void DesignToWindow_IsInverseOfWindowToDesign()
    {
        var viewport = CreateFixed();
        var window = new Vector2(700f, 400f);

        var roundTrip = viewport.DesignToWindow(viewport.WindowToDesign(window));

        roundTrip.X.Should().BeApproximately(window.X, 0.01f);
        roundTrip.Y.Should().BeApproximately(window.Y, 0.01f);
    }

    [Fact]
    public void WindowToDesign_WhenOutputIsHighDpi_ScalesWindowUnitsToPixels()
    {
        var viewport = CreateFixed();

        viewport.Update(960, 600, 1920, 1200);

        viewport.WindowToDesign(new Vector2(480f, 300f)).Should().Be(new Vector2(640f, 360f));
        viewport.DesignToWindow(new Vector2(640f, 360f)).Should().Be(new Vector2(480f, 300f));
    }

    [Fact]
    public void WindowToDesignDelta_AppliesScaleOnly()
    {
        var viewport = CreateFixed();

        viewport.WindowToDesignDelta(new Vector2(3f, 3f)).Should().Be(new Vector2(2f, 2f));
    }

    [Fact]
    public void TryWindowToDesign_OverBar_ReturnsFalseButStillProvidesPosition()
    {
        var viewport = CreateFixed();

        viewport.TryWindowToDesign(new Vector2(10f, 10f), out var design).Should().BeFalse();
        design.Y.Should().BeLessThan(0f);
        viewport.TryWindowToDesign(new Vector2(960f, 600f), out _).Should().BeTrue();
    }

    [Fact]
    public void ScaleMode_Change_RecomputesLayout()
    {
        var viewport = CreateFixed(1000, 1000);
        viewport.Layout.Destination.Height.Should().BeLessThan(1000f);

        viewport.ScaleMode = ViewportScaleMode.Stretch;

        viewport.Layout.Destination.Height.Should().Be(1000f);
        viewport.WindowToDesign(new Vector2(500f, 500f)).Should().Be(new Vector2(640f, 360f));
    }

    [Fact]
    public void Update_WithDegenerateOutput_DoesNotThrowAndConvertsUnchanged()
    {
        var viewport = CreateFixed();

        viewport.Update(0, 0, 0, 0);

        viewport.Layout.IsValid.Should().BeFalse();
        viewport.WindowToDesign(new Vector2(5f, 6f)).Should().Be(new Vector2(5f, 6f));
        viewport.DesignToWindow(new Vector2(5f, 6f)).Should().Be(new Vector2(5f, 6f));
    }

    [Fact]
    public void Update_Resize_ChangesLayout()
    {
        var viewport = CreateFixed(1280, 720);
        viewport.WindowToDesign(new Vector2(640f, 360f)).Should().Be(new Vector2(640f, 360f));

        viewport.Update(2560, 1440, 2560, 1440);

        viewport.WindowToDesign(new Vector2(1280f, 720f)).Should().Be(new Vector2(640f, 360f));
        viewport.Layout.Scale.Should().Be(new Vector2(2f, 2f));
    }
}
