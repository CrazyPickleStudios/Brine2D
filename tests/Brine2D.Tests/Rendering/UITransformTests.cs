using System.Numerics;
using Brine2D.Core;
using Brine2D.Rendering;
using FluentAssertions;

namespace Brine2D.Tests.Rendering;

public class UITransformTests
{
    [Fact]
    public void Identity_LeavesPositionsUnchanged()
    {
        UITransform.Identity.Apply(new Vector2(10f, 20f)).Should().Be(new Vector2(10f, 20f));
        UITransform.Identity.Matrix.Should().Be(Matrix4x4.Identity);
    }

    [Fact]
    public void From_InvalidLayout_IsIdentity()
    {
        var layout = ViewportLayout.Compute(1280, 720, 0, 0, ViewportScaleMode.Fit);

        UITransform.From(layout).Should().Be(UITransform.Identity);
    }

    [Fact]
    public void From_LetterboxedFit_MapsDesignCornersToDestination()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);

        var transform = UITransform.From(layout);

        transform.Scale.Should().Be(new Vector2(1.5f, 1.5f));
        transform.Apply(Vector2.Zero).Should().Be(new Vector2(0f, 60f));
        transform.Apply(new Vector2(1280f, 720f)).Should().Be(new Vector2(1920f, 1140f));
    }

    [Fact]
    public void From_FillCropsSource_MapsVisibleSourceOriginToOutputOrigin()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1000, 1000, ViewportScaleMode.Fill);

        var transform = UITransform.From(layout);

        transform.Apply(new Vector2(280f, 0f)).Should().Be(Vector2.Zero);

        var center = transform.Apply(new Vector2(640f, 360f));
        center.X.Should().BeApproximately(500f, 0.01f);
        center.Y.Should().BeApproximately(500f, 0.01f);
    }

    [Fact]
    public void From_AgreesWithDesignToOutput()
    {
        var layout = ViewportLayout.Compute(1280, 720, 1920, 1200, ViewportScaleMode.Fit);
        var transform = UITransform.From(layout);
        var point = new Vector2(333f, 111f);

        transform.Apply(point).Should().Be(layout.DesignToOutput(point));
    }

    [Fact]
    public void Matrix_AppliesScaleThenOffset()
    {
        var transform = new UITransform(new Vector2(2f, 3f), new Vector2(10f, 20f));

        Vector2.Transform(new Vector2(5f, 5f), transform.Matrix).Should().Be(new Vector2(20f, 35f));
    }

    [Fact]
    public void MapScissor_WithoutScissor_CoversTarget()
    {
        var rect = SDL3Renderer.MapScissor(null, 1920, 1080, null);

        (rect.X, rect.Y, rect.W, rect.H).Should().Be((0, 0, 1920, 1080));
    }

    [Fact]
    public void MapScissor_WithoutTransform_UsesRectAsIs()
    {
        var rect = SDL3Renderer.MapScissor(new Rectangle(10f, 20f, 30f, 40f), 1280, 720, null);

        (rect.X, rect.Y, rect.W, rect.H).Should().Be((10, 20, 30, 40));
    }

    [Fact]
    public void MapScissor_WithTransform_ScalesAndOffsetsToOutputPixels()
    {
        var transform = new UITransform(new Vector2(1.5f, 1.5f), new Vector2(0f, 60f));

        var rect = SDL3Renderer.MapScissor(new Rectangle(100f, 100f, 200f, 100f), 1920, 1200, transform);

        (rect.X, rect.Y, rect.W, rect.H).Should().Be((150, 210, 300, 150));
    }

    [Fact]
    public void MapScissor_WithTransform_ClampsToTarget()
    {
        var transform = new UITransform(new Vector2(1.5f, 1.5f), new Vector2(0f, 60f));

        var rect = SDL3Renderer.MapScissor(new Rectangle(-100f, -100f, 5000f, 5000f), 1920, 1200, transform);

        (rect.X, rect.Y, rect.W, rect.H).Should().Be((0, 0, 1920, 1200));
    }

    [Fact]
    public void MapScissor_WithTransform_FullyOutsideTarget_IsEmpty()
    {
        var transform = new UITransform(new Vector2(1f, 1f), Vector2.Zero);

        var rect = SDL3Renderer.MapScissor(new Rectangle(2000f, 2000f, 50f, 50f), 1280, 720, transform);

        rect.W.Should().Be(0);
        rect.H.Should().Be(0);
    }

    [Fact]
    public void ReportsDesignResolution_BetweenFramesAfterPostProcessing_IsTrue()
    {
        var result = SDL3Renderer.ReportsDesignResolution(
            isFixedResolution: true,
            usePostProcessing: true,
            hasActiveFrame: false,
            postProcessingApplied: true,
            overlayActive: false,
            nativeUIActive: false);

        result.Should().BeTrue();
    }

    [Fact]
    public void ReportsDesignResolution_InFrameAfterPostProcessingWithoutOverlay_IsFalse()
    {
        var result = SDL3Renderer.ReportsDesignResolution(
            isFixedResolution: true,
            usePostProcessing: true,
            hasActiveFrame: true,
            postProcessingApplied: true,
            overlayActive: false,
            nativeUIActive: false);

        result.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    public void ReportsDesignResolution_InFrame_FollowsPhase(bool postProcessingApplied, bool overlayActive, bool nativeUIActive, bool expected)
    {
        var result = SDL3Renderer.ReportsDesignResolution(true, true, true, postProcessingApplied, overlayActive, nativeUIActive);

        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void ReportsDesignResolution_WithoutFixedResolutionAndPostProcessing_IsFalse(bool isFixedResolution, bool usePostProcessing)
    {
        var result = SDL3Renderer.ReportsDesignResolution(isFixedResolution, usePostProcessing, false, false, false, false);

        result.Should().BeFalse();
    }
}
