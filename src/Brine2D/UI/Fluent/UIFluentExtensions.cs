using System.Numerics;

namespace Brine2D.UI;

/// <summary>
/// Fluent, chainable configuration helpers for any <see cref="IUIComponent"/>. These are
/// pure sugar over existing mutable properties — nothing here changes rendering/input
/// behavior, so existing construction patterns keep working unchanged.
/// </summary>
public static class UIFluentExtensions
{
    /// <summary>
    /// Sets <see cref="IUIComponent.Name"/> and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T Named<T>(this T component, string name) where T : IUIComponent
    {
        component.Name = name;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.ZOrder"/> and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T WithZOrder<T>(this T component, int zOrder) where T : IUIComponent
    {
        component.ZOrder = zOrder;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.TabIndex"/> and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T WithTabIndex<T>(this T component, int tabIndex) where T : IUIComponent
    {
        component.TabIndex = tabIndex;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.Tooltip"/> and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T WithTooltip<T>(this T component, UITooltip tooltip) where T : IUIComponent
    {
        component.Tooltip = tooltip;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.Visible"/> to <paramref name="visible"/> and returns
    /// <paramref name="component"/> for chaining.
    /// </summary>
    public static T Visible<T>(this T component, bool visible = true) where T : IUIComponent
    {
        component.Visible = visible;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.Visible"/> to <c>false</c> and returns
    /// <paramref name="component"/> for chaining.
    /// </summary>
    public static T Hidden<T>(this T component) where T : IUIComponent => component.Visible(false);

    /// <summary>
    /// Sets <see cref="IUIComponent.Enabled"/> to <paramref name="enabled"/> and returns
    /// <paramref name="component"/> for chaining.
    /// </summary>
    public static T Enabled<T>(this T component, bool enabled = true) where T : IUIComponent
    {
        component.Enabled = enabled;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.Enabled"/> to <c>false</c> and returns
    /// <paramref name="component"/> for chaining.
    /// </summary>
    public static T Disabled<T>(this T component) where T : IUIComponent => component.Enabled(false);

    /// <summary>
    /// Sets <see cref="IUIComponent.Position"/> and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T At<T>(this T component, Vector2 position) where T : IUIComponent
    {
        component.Position = position;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.Position"/> from <paramref name="x"/>/<paramref name="y"/>
    /// and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T At<T>(this T component, float x, float y) where T : IUIComponent => component.At(new Vector2(x, y));

    /// <summary>
    /// Sets <see cref="IUIComponent.Size"/> and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T Sized<T>(this T component, Vector2 size) where T : IUIComponent
    {
        component.Size = size;
        return component;
    }

    /// <summary>
    /// Sets <see cref="IUIComponent.Size"/> from <paramref name="width"/>/<paramref name="height"/>
    /// and returns <paramref name="component"/> for chaining.
    /// </summary>
    public static T Sized<T>(this T component, float width, float height) where T : IUIComponent => component.Sized(new Vector2(width, height));

    /// <summary>
    /// Runs <paramref name="configure"/> against <paramref name="component"/> and returns it,
    /// allowing arbitrary imperative configuration (including non-fluent members/events)
    /// to be inlined into a fluent chain without breaking it.
    /// </summary>
    public static T Configure<T>(this T component, Action<T> configure) where T : IUIComponent
    {
        configure(component);
        return component;
    }
}
