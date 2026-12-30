using System.Numerics;
using Brine2D.Rendering;

namespace Brine2D.UI;

/// <summary>
/// Helpers for resolving <see cref="UIAnchor"/> origins and computing hit-test
/// offsets for anchored components.
/// </summary>
public static class UIAnchorResolver
{
    /// <summary>
    /// Resolves the top-left screen-space origin for a component of the given
    /// <paramref name="size"/> anchored at <paramref name="anchor"/> within a screen of
    /// <paramref name="screenWidth"/> x <paramref name="screenHeight"/>. Center/right/bottom
    /// anchors are size-aware: they subtract the component's own size (fully for edge anchors,
    /// by half for center anchors) so the component's edge/center lands exactly on the anchor
    /// point rather than the component's top-left corner.
    /// </summary>
    internal static Vector2 Resolve(UIAnchor anchor, float screenWidth, float screenHeight, Vector2 size) =>
        anchor switch
        {
            UIAnchor.TopLeft => new Vector2(0, 0),
            UIAnchor.TopCenter => new Vector2((screenWidth - size.X) / 2f, 0),
            UIAnchor.TopRight => new Vector2(screenWidth - size.X, 0),
            UIAnchor.MiddleLeft => new Vector2(0, (screenHeight - size.Y) / 2f),
            UIAnchor.MiddleCenter => new Vector2((screenWidth - size.X) / 2f, (screenHeight - size.Y) / 2f),
            UIAnchor.MiddleRight => new Vector2(screenWidth - size.X, (screenHeight - size.Y) / 2f),
            UIAnchor.BottomLeft => new Vector2(0, screenHeight - size.Y),
            UIAnchor.BottomCenter => new Vector2((screenWidth - size.X) / 2f, screenHeight - size.Y),
            UIAnchor.BottomRight => new Vector2(screenWidth - size.X, screenHeight - size.Y),
            _ => Vector2.Zero
        };

    /// <summary>
    /// Brings the size of an auto-sized component up to date before its anchor is resolved, so the anchor
    /// uses the current content instead of the previous frame's.
    /// </summary>
    internal static void RefreshAutoSize(IUIComponent component, IRenderer renderer)
    {
        if (component is IUIAutoSized autoSized)
            autoSized.RefreshAutoSize(renderer);
    }

    /// <summary>
    /// Returns the resolved screen-space position for an anchored component without
    /// modifying its stored <see cref="IUIComponent.Position"/>.
    /// </summary>
    internal static Vector2 ResolveAnchoredPosition(IAnchoredUIComponent component, Vector2 screenSize)
    {
        var anchorOrigin = Resolve(component.Anchor, screenSize.X, screenSize.Y, component.Size);
        return anchorOrigin + component.AnchorOffset;
    }

    /// <summary>
    /// Returns the offset to add to incoming screen positions before hit-testing
    /// an anchored component. Returns <see cref="Vector2.Zero"/> for non-anchored
    /// components and for <see cref="UIAnchor.TopLeft"/> with no offset.
    /// </summary>
    internal static Vector2 ComputeInputOffsetForAnchored(IUIComponent component, Vector2 screenSize)
    {
        if (component is not IAnchoredUIComponent anchored)
            return Vector2.Zero;

        if (anchored.Anchor == UIAnchor.TopLeft && anchored.AnchorOffset == Vector2.Zero)
            return Vector2.Zero;

        var resolved = ResolveAnchoredPosition(anchored, screenSize);
        return anchored.Position - resolved;
    }

    /// <summary>
    /// Computes the <see cref="IAnchoredUIComponent.AnchorOffset"/> needed to keep a component's
    /// leading edge (left for horizontal center/right anchors, top for vertical middle/bottom
    /// anchors) fixed in screen space as its <see cref="IUIComponent.Size"/> shrinks or grows,
    /// e.g. a stat bar fill clipped to reflect <c>current/max</c>.
    /// </summary>
    /// <remarks>
    /// Without this, resizing a component anchored with a size-aware anchor (center/right/bottom)
    /// shifts its resolved position because <see cref="Resolve"/> derives the origin from the
    /// component's own size — a shrinking fill would appear to drain from its center/right edge
    /// instead of staying pinned to its left/top edge. Call this whenever <paramref name="currentSize"/>
    /// changes, passing the offset and size that were valid when the component was first anchored
    /// at its natural ("full") size.
    /// </remarks>
    /// <param name="anchor">The component's <see cref="IAnchoredUIComponent.Anchor"/>.</param>
    /// <param name="baseOffset">The <see cref="IAnchoredUIComponent.AnchorOffset"/> that was valid at <paramref name="baseSize"/>.</param>
    /// <param name="baseSize">The component's <see cref="IUIComponent.Size"/> when <paramref name="baseOffset"/> was captured.</param>
    /// <param name="currentSize">The component's current (possibly resized) <see cref="IUIComponent.Size"/>.</param>
    public static Vector2 ComputePinnedLeadingEdgeOffset(UIAnchor anchor, Vector2 baseOffset, Vector2 baseSize, Vector2 currentSize)
    {
        var (xKind, yKind) = AnchorAxisKinds(anchor);
        var deltaX = baseSize.X - currentSize.X;
        var deltaY = baseSize.Y - currentSize.Y;

        var compensationX = xKind switch
        {
            AxisAnchorKind.End => -deltaX,
            AxisAnchorKind.Center => -deltaX / 2f,
            _ => 0f
        };

        var compensationY = yKind switch
        {
            AxisAnchorKind.End => -deltaY,
            AxisAnchorKind.Center => -deltaY / 2f,
            _ => 0f
        };

        return baseOffset + new Vector2(compensationX, compensationY);
    }

    /// <summary>
    /// Computes the <see cref="IAnchoredUIComponent.AnchorOffset"/> needed to keep a component's
    /// trailing edge (right for horizontal center/left anchors, bottom for vertical middle/top
    /// anchors) fixed in screen space as its <see cref="IUIComponent.Size"/> shrinks or grows —
    /// the mirror image of <see cref="ComputePinnedLeadingEdgeOffset"/>.
    /// </summary>
    /// <remarks>
    /// For <c>Start</c>/<c>End</c>-kind axes, one edge is already naturally fixed by
    /// <see cref="Resolve"/> without any compensation (e.g. a <see cref="UIAnchor.MiddleRight"/>
    /// component's right edge never moves as its width changes) — <see cref="ComputePinnedLeadingEdgeOffset"/>
    /// exists to pin the <em>other</em>, naturally-moving edge instead. But for <c>Center</c>-kind
    /// axes (e.g. <see cref="UIAnchor.MiddleLeft"/>/<see cref="UIAnchor.MiddleRight"/> on the
    /// vertical axis) <em>both</em> edges move as size changes — the center is what's fixed — so
    /// leading vs. trailing is a genuine choice, not an assumption: a vertically-draining orb
    /// fill anchored <see cref="UIAnchor.MiddleLeft"/> needs its <em>bottom</em> edge pinned (this
    /// method) to drain top-down from a fixed bottom, not its top edge (<see cref="ComputePinnedLeadingEdgeOffset"/>),
    /// which would instead fill bottom-up from a fixed top.
    /// </remarks>
    /// <param name="anchor">The component's <see cref="IAnchoredUIComponent.Anchor"/>.</param>
    /// <param name="baseOffset">The <see cref="IAnchoredUIComponent.AnchorOffset"/> that was valid at <paramref name="baseSize"/>.</param>
    /// <param name="baseSize">The component's <see cref="IUIComponent.Size"/> when <paramref name="baseOffset"/> was captured.</param>
    /// <param name="currentSize">The component's current (possibly resized) <see cref="IUIComponent.Size"/>.</param>
    public static Vector2 ComputePinnedTrailingEdgeOffset(UIAnchor anchor, Vector2 baseOffset, Vector2 baseSize, Vector2 currentSize)
    {
        var (xKind, yKind) = AnchorAxisKinds(anchor);
        var deltaX = baseSize.X - currentSize.X;
        var deltaY = baseSize.Y - currentSize.Y;

        var compensationX = xKind switch
        {
            AxisAnchorKind.Start => deltaX,
            AxisAnchorKind.Center => deltaX / 2f,
            _ => 0f
        };

        var compensationY = yKind switch
        {
            AxisAnchorKind.Start => deltaY,
            AxisAnchorKind.Center => deltaY / 2f,
            _ => 0f
        };

        return baseOffset + new Vector2(compensationX, compensationY);
    }

    private enum AxisAnchorKind
    {
        Start,
        Center,
        End
    }

    private static (AxisAnchorKind X, AxisAnchorKind Y) AnchorAxisKinds(UIAnchor anchor) =>
        anchor switch
        {
            UIAnchor.TopLeft => (AxisAnchorKind.Start, AxisAnchorKind.Start),
            UIAnchor.TopCenter => (AxisAnchorKind.Center, AxisAnchorKind.Start),
            UIAnchor.TopRight => (AxisAnchorKind.End, AxisAnchorKind.Start),
            UIAnchor.MiddleLeft => (AxisAnchorKind.Start, AxisAnchorKind.Center),
            UIAnchor.MiddleCenter => (AxisAnchorKind.Center, AxisAnchorKind.Center),
            UIAnchor.MiddleRight => (AxisAnchorKind.End, AxisAnchorKind.Center),
            UIAnchor.BottomLeft => (AxisAnchorKind.Start, AxisAnchorKind.End),
            UIAnchor.BottomCenter => (AxisAnchorKind.Center, AxisAnchorKind.End),
            UIAnchor.BottomRight => (AxisAnchorKind.End, AxisAnchorKind.End),
            _ => (AxisAnchorKind.Start, AxisAnchorKind.Start)
        };
}
