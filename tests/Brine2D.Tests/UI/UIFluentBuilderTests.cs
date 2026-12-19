using Brine2D.Core;
using Brine2D.Input;
using Brine2D.UI;
using FluentAssertions;
using NSubstitute;
using System.Numerics;

namespace Brine2D.Tests.UI;

public class UIFluentBuilderTests
{
    private static IInputContext MakeInput()
    {
        var input = Substitute.For<IInputContext>();
        input.MousePosition.Returns(Vector2.Zero);
        input.ScrollWheelDelta.Returns(0f);
        return input;
    }

    #region Generic component sugar

    [Fact]
    public void Named_SetsNameAndReturnsSameInstance()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f));

        var result = panel.Named("MyPanel");

        result.Should().BeSameAs(panel);
        panel.Name.Should().Be("MyPanel");
    }

    [Fact]
    public void WithZOrder_SetsZOrder()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).WithZOrder(5);

        panel.ZOrder.Should().Be(5);
    }

    [Fact]
    public void WithTabIndex_SetsTabIndex()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).WithTabIndex(3);

        panel.TabIndex.Should().Be(3);
    }

    [Fact]
    public void Hidden_SetsVisibleFalse()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).Hidden();

        panel.Visible.Should().BeFalse();
    }

    [Fact]
    public void Visible_WithFalseArgument_SetsVisibleFalse()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).Visible(false);

        panel.Visible.Should().BeFalse();
    }

    [Fact]
    public void Disabled_SetsEnabledFalse()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).Disabled();

        panel.Enabled.Should().BeFalse();
    }

    [Fact]
    public void At_SetsPosition()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).At(5f, 7f);

        panel.Position.Should().Be(new Vector2(5f, 7f));
    }

    [Fact]
    public void Sized_SetsSize()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f)).Sized(40f, 20f);

        panel.Size.Should().Be(new Vector2(40f, 20f));
    }

    [Fact]
    public void Configure_RunsActionAndReturnsSameInstance()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(10f, 10f));

        var result = panel.Configure(p => p.BlocksInput = true);

        result.Should().BeSameAs(panel);
        panel.BlocksInput.Should().BeTrue();
    }

    #endregion

    #region Anchor sugar

    [Fact]
    public void AnchorTo_SetsAnchorAndOffset()
    {
        var label = new UILabel("hi").AnchorTo(UIAnchor.BottomCenter, new Vector2(1f, 2f));

        label.Anchor.Should().Be(UIAnchor.BottomCenter);
        label.AnchorOffset.Should().Be(new Vector2(1f, 2f));
    }

    [Fact]
    public void AnchorTo_WithXY_SetsAnchorAndOffset()
    {
        var label = new UILabel("hi").AnchorTo(UIAnchor.TopRight, 3f, 4f);

        label.Anchor.Should().Be(UIAnchor.TopRight);
        label.AnchorOffset.Should().Be(new Vector2(3f, 4f));
    }

    #endregion

    #region Container composition

    [Fact]
    public void UIPanel_With_AddsChildAndReturnsParent()
    {
        var child = new UILabel("child");
        var panel = new UIPanel(Vector2.Zero, new Vector2(100f, 100f))
            .With(child, c => c.Color = Color.Red);

        panel.GetChildren().Should().ContainSingle().Which.Should().BeSameAs(child);
        child.Color.Should().Be(Color.Red);
    }

    [Fact]
    public void UIPanel_AddChild_ReturnsChildForCapture()
    {
        var panel = new UIPanel(Vector2.Zero, new Vector2(100f, 100f));

        var label = panel.AddChild(new UILabel("child"), c => c.Color = Color.Blue);

        panel.GetChildren().Should().Contain(label);
        label.Color.Should().Be(Color.Blue);
    }

    [Fact]
    public void UIStackPanel_With_AddsChild()
    {
        var child = new UILabel("child");
        var stack = new UIStackPanel(Vector2.Zero).With(child);

        stack.GetChildren().Should().ContainSingle().Which.Should().BeSameAs(child);
    }

    [Fact]
    public void UIGrid_With_AddsChild()
    {
        var child = new UILabel("child");
        var grid = new UIGrid(Vector2.Zero).With(child);

        grid.GetChildren().Should().ContainSingle().Which.Should().BeSameAs(child);
    }

    [Fact]
    public void UICanvas_With_AddsComponentAndReturnsCanvas()
    {
        using var canvas = new UICanvas(MakeInput());
        var label = new UILabel("hud").Named("hud");

        var result = canvas.With(label);

        result.Should().BeSameAs(canvas);
        canvas.FindByName("hud").Should().BeSameAs(label);
    }

    [Fact]
    public void UICanvas_AddComponent_ReturnsComponentForCapture()
    {
        using var canvas = new UICanvas(MakeInput());

        var label = canvas.AddComponent(new UILabel("hud").Named("hud"));

        canvas.FindByName("hud").Should().BeSameAs(label);
    }

    #endregion

    #region Pinned anchor (dynamic-size compensation)

    [Fact]
    public void PinAnchor_Resize_KeepsLeadingEdgeFixedForBottomCenterAnchor()
    {
        // Simulates a stat bar fill: anchored BottomCenter under a border, then clipped to 50%.
        var fill = new UIImage(null, Vector2.Zero, new Vector2(200f, 20f))
            .AnchorTo(UIAnchor.BottomCenter, new Vector2(0f, -10f));

        var pinned = fill.PinAnchor();

        var screenSize = new Vector2(800f, 600f);
        var fullOrigin = UIAnchorResolver.ResolveAnchoredPosition(fill, screenSize);

        pinned.Resize(new Vector2(100f, 20f));

        var halfOrigin = UIAnchorResolver.ResolveAnchoredPosition(fill, screenSize);

        // Left edge (origin.X) should stay fixed even though width halved.
        halfOrigin.X.Should().BeApproximately(fullOrigin.X, 0.01f);
        // Vertical position (Start-kind axis on BottomCenter is End, but height didn't change) stays the same.
        halfOrigin.Y.Should().BeApproximately(fullOrigin.Y, 0.01f);
    }

    [Fact]
    public void ComputePinnedLeadingEdgeOffset_MiddleLeftAnchor_NoCompensationNeeded()
    {
        var offset = UIAnchorResolver.ComputePinnedLeadingEdgeOffset(
            UIAnchor.MiddleLeft,
            baseOffset: new Vector2(5f, 5f),
            baseSize: new Vector2(100f, 20f),
            currentSize: new Vector2(40f, 20f));

        // Start-kind on X axis: no compensation needed since origin doesn't depend on size.
        offset.Should().Be(new Vector2(5f, 5f));
    }

    [Fact]
    public void ComputePinnedLeadingEdgeOffset_TopRightAnchor_CompensatesFullDelta()
    {
        var offset = UIAnchorResolver.ComputePinnedLeadingEdgeOffset(
            UIAnchor.TopRight,
            baseOffset: Vector2.Zero,
            baseSize: new Vector2(100f, 20f),
            currentSize: new Vector2(60f, 20f));

        // End-kind anchor: width shrank by 40, offset.X should shift by -(-40) = +40 is wrong;
        // compensation is -delta where delta = baseSize - currentSize = 40, so -40.
        offset.X.Should().BeApproximately(-40f, 0.01f);
        offset.Y.Should().BeApproximately(0f, 0.01f);
    }

    [Fact]
    public void ComputePinnedLeadingEdgeOffset_MiddleCenterAnchor_CompensatesHalfDelta()
    {
        var offset = UIAnchorResolver.ComputePinnedLeadingEdgeOffset(
            UIAnchor.MiddleCenter,
            baseOffset: Vector2.Zero,
            baseSize: new Vector2(100f, 50f),
            currentSize: new Vector2(60f, 50f));

        offset.X.Should().BeApproximately(-20f, 0.01f);
        offset.Y.Should().BeApproximately(0f, 0.01f);
    }

    [Fact]
    public void PinTrailingEdge_Resize_KeepsBottomEdgeFixedForMiddleLeftAnchor()
    {
        // Simulates a vertically draining resource orb fill: anchored MiddleLeft, shrinking
        // height should keep the bottom edge fixed and drain from the top instead of the bottom.
        var fill = new UIImage(null, Vector2.Zero, new Vector2(20f, 100f))
            .AnchorTo(UIAnchor.MiddleLeft, Vector2.Zero);

        var pinned = fill.PinTrailingEdge();

        var screenSize = new Vector2(800f, 600f);
        var fullOrigin = UIAnchorResolver.ResolveAnchoredPosition(fill, screenSize);
        var fullBottom = fullOrigin.Y + fill.Size.Y;

        pinned.Resize(new Vector2(20f, 40f));

        var halfOrigin = UIAnchorResolver.ResolveAnchoredPosition(fill, screenSize);
        var halfBottom = halfOrigin.Y + fill.Size.Y;

        // Bottom edge should stay fixed even though height shrank.
        halfBottom.Should().BeApproximately(fullBottom, 0.01f);
        // Top edge should have moved down since the fill drained from the top.
        halfOrigin.Y.Should().BeGreaterThan(fullOrigin.Y);
    }

    [Fact]
    public void ComputePinnedTrailingEdgeOffset_MiddleRightAnchor_NoCompensationNeeded()
    {
        var offset = UIAnchorResolver.ComputePinnedTrailingEdgeOffset(
            UIAnchor.MiddleRight,
            baseOffset: new Vector2(5f, 5f),
            baseSize: new Vector2(100f, 20f),
            currentSize: new Vector2(40f, 20f));

        // End-kind on X axis: no compensation needed since the right edge is already fixed.
        offset.Should().Be(new Vector2(5f, 5f));
    }

    [Fact]
    public void ComputePinnedTrailingEdgeOffset_TopLeftAnchor_CompensatesFullDelta()
    {
        var offset = UIAnchorResolver.ComputePinnedTrailingEdgeOffset(
            UIAnchor.TopLeft,
            baseOffset: Vector2.Zero,
            baseSize: new Vector2(100f, 20f),
            currentSize: new Vector2(60f, 20f));

        // Start-kind anchor: width shrank by 40, so offset.X should shift by +delta = +40
        // to keep the right edge (origin.X + size.X) fixed.
        offset.X.Should().BeApproximately(40f, 0.01f);
        offset.Y.Should().BeApproximately(0f, 0.01f);
    }

    [Fact]
    public void ComputePinnedTrailingEdgeOffset_MiddleCenterAnchor_CompensatesHalfDelta()
    {
        var offset = UIAnchorResolver.ComputePinnedTrailingEdgeOffset(
            UIAnchor.MiddleCenter,
            baseOffset: Vector2.Zero,
            baseSize: new Vector2(100f, 50f),
            currentSize: new Vector2(60f, 50f));

        offset.X.Should().BeApproximately(20f, 0.01f);
        offset.Y.Should().BeApproximately(0f, 0.01f);
    }

    #endregion
}
