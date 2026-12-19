using System.Numerics;

namespace Brine2D.UI;

/// <summary>
/// Fluent, chainable configuration helpers for <see cref="IAnchoredUIComponent"/>.
/// </summary>
public static class UIAnchorFluentExtensions
{
    /// <summary>
    /// Sets <see cref="IAnchoredUIComponent.Anchor"/> and <see cref="IAnchoredUIComponent.AnchorOffset"/>
    /// and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T AnchorTo<T>(this T component, UIAnchor anchor, Vector2 offset = default) where T : IAnchoredUIComponent
    {
        component.Anchor = anchor;
        component.AnchorOffset = offset;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IAnchoredUIComponent.Anchor"/> and <see cref="IAnchoredUIComponent.AnchorOffset"/>
    /// from <paramref name="offsetX"/>/<paramref name="offsetY"/> and returns
    /// <paramref name="component"/> for chaining.
    /// </summary>
    public static T AnchorTo<T>(this T component, UIAnchor anchor, float offsetX, float offsetY) where T : IAnchoredUIComponent =>
        component.AnchorTo(anchor, new Vector2(offsetX, offsetY));

    /// <summary>
    /// Captures <paramref name="component"/>'s current <see cref="IUIComponent.Size"/> and
    /// <see cref="IAnchoredUIComponent.AnchorOffset"/> as the "full size" baseline for
    /// <see cref="UIPinnedAnchor{T}.Resize"/>, so the component can later shrink/grow (e.g. a
    /// stat bar fill clipped to reflect <c>current/max</c>) while staying pinned to its leading
    /// edge instead of drifting around its anchor point.
    /// </summary>
    public static UIPinnedAnchor<T> PinAnchor<T>(this T component) where T : IAnchoredUIComponent =>
        new(component, component.AnchorOffset, component.Size, pinTrailingEdge: false);

    /// <summary>
    /// Same as <see cref="PinAnchor{T}"/> but pins the component's trailing edge (right for
    /// horizontal center/left anchors, bottom for vertical middle/top anchors) instead of its
    /// leading edge as its <see cref="IUIComponent.Size"/> later shrinks/grows via
    /// <see cref="UIPinnedAnchor{T}.Resize"/> — e.g. a bottom-up draining resource orb fill
    /// anchored <see cref="UIAnchor.MiddleLeft"/>/<see cref="UIAnchor.MiddleRight"/>.
    /// </summary>
    public static UIPinnedAnchor<T> PinTrailingEdge<T>(this T component) where T : IAnchoredUIComponent =>
        new(component, component.AnchorOffset, component.Size, pinTrailingEdge: true);
}

/// <summary>
/// Tracks the "full size" baseline for a component anchored with a size-aware
/// <see cref="UIAnchor"/>, so its size can later change while its leading edge stays pinned
/// in screen space. Obtain one via <see cref="UIAnchorFluentExtensions.PinAnchor{T}"/>.
/// </summary>
public readonly struct UIPinnedAnchor<T> where T : IAnchoredUIComponent
{
    private readonly T _component;
    private readonly Vector2 _baseOffset;
    private readonly Vector2 _baseSize;
    private readonly bool _pinTrailingEdge;

    internal UIPinnedAnchor(T component, Vector2 baseOffset, Vector2 baseSize, bool pinTrailingEdge)
    {
        _component = component;
        _baseOffset = baseOffset;
        _baseSize = baseSize;
        _pinTrailingEdge = pinTrailingEdge;
    }

    /// <summary>
    /// Sets the component's <see cref="IUIComponent.Size"/> to <paramref name="newSize"/> and
    /// recomputes its <see cref="IAnchoredUIComponent.AnchorOffset"/> so its leading edge stays
    /// fixed relative to where it was at the captured "full" size. Returns the component for chaining.
    /// </summary>
    public T Resize(Vector2 newSize)
    {
        _component.Size = newSize;
        _component.AnchorOffset = _pinTrailingEdge
            ? UIAnchorResolver.ComputePinnedTrailingEdgeOffset(_component.Anchor, _baseOffset, _baseSize, newSize)
            : UIAnchorResolver.ComputePinnedLeadingEdgeOffset(_component.Anchor, _baseOffset, _baseSize, newSize);
        return _component;
    }
}
