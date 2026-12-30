using System.Numerics;
using Brine2D.Rendering;

namespace Brine2D.UI;

/// <summary>
/// Base interface for all UI components.
/// </summary>
public interface IUIComponent
{
    /// <summary>
    /// Optional name used to look up this component by <see cref="UICanvas.FindByName"/>.
    /// </summary>
    string? Name { get; set; }
    /// <summary>
    /// Position in screen space (pixels).
    /// </summary>
    Vector2 Position { get; set; }

    /// <summary>
    /// Size in pixels.
    /// </summary>
    Vector2 Size { get; set; }

    /// <summary>
    /// Whether this component is visible.
    /// </summary>
    bool Visible { get; set; }

    /// <summary>
    /// Whether this component is enabled (can receive input).
    /// </summary>
    bool Enabled { get; set; }

    /// <summary>
    /// Tab-focus order. Lower values receive focus first; equal values fall back to
    /// canvas add-order (last-added first). Defaults to <see cref="int.MaxValue"/>.
    /// </summary>
    int TabIndex { get; set; }

    /// <summary>
    /// Whether Tab and gamepad navigation can move focus to this component, and whether
    /// <see cref="UICanvas.SetFocus"/> accepts it. Set to <c>false</c> to keep a control out of
    /// keyboard and gamepad navigation while it stays visible and clickable with the mouse.
    /// Defaults to <c>true</c> on controls that can take focus. Components that are never focus
    /// targets, such as labels and panels, return <c>false</c> and ignore the setter.
    /// </summary>
    /// <remarks>
    /// Clearing this on a control that already has focus does not remove that focus. It only stops
    /// navigation from landing on the control again.
    /// </remarks>
    bool Focusable
    {
        get => false;
        set { }
    }

    /// <summary>
    /// Visual and input stacking order. Higher values render on top; equal values fall back
    /// to canvas add-order (last-added on top). Defaults to <c>0</c>.
    /// </summary>
    int ZOrder { get; set; }

    /// <summary>
    /// Optional tooltip for this component.
    /// </summary>
    UITooltip? Tooltip { get; set; }

    /// <summary>
    /// Called each frame to advance component logic.
    /// </summary>
    void Update(float deltaTime);

    /// <summary>
    /// Renders the component.
    /// </summary>
    void Render(IRenderer renderer);

    /// <summary>
    /// Returns true if <paramref name="screenPosition"/> is within this component's bounds.
    /// </summary>
    bool Contains(Vector2 screenPosition);
}