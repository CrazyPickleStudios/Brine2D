namespace Brine2D.UI;

/// <summary>
/// Fluent composition helpers for UI containers, allowing hierarchies to be built as a single
/// chained expression (e.g. <c>new UIPanel(pos, size).With(new UIImage(...)).With(new UILabel(...))</c>)
/// instead of a sequence of separate <c>AddChild</c> statements.
/// </summary>
public static class UIContainerFluentExtensions
{
    /// <summary>
    /// Adds <paramref name="child"/> to <paramref name="panel"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="panel"/>
    /// for further chaining.
    /// </summary>
    public static UIPanel With<TChild>(this UIPanel panel, TChild child, Action<TChild>? configure = null) where TChild : IUIComponent
    {
        configure?.Invoke(child);
        panel.AddChild(child);
        return panel;
    }

    /// <summary>
    /// Adds <paramref name="child"/> to <paramref name="panel"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="child"/>
    /// so it can be captured for later reference.
    /// </summary>
    public static TChild AddChild<TChild>(this UIPanel panel, TChild child, Action<TChild>? configure = null) where TChild : IUIComponent
    {
        configure?.Invoke(child);
        panel.AddChild((IUIComponent)child);
        return child;
    }

    /// <summary>
    /// Adds <paramref name="child"/> to <paramref name="panel"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="panel"/>
    /// for further chaining.
    /// </summary>
    public static UIStackPanel With<TChild>(this UIStackPanel panel, TChild child, Action<TChild>? configure = null) where TChild : IUIComponent
    {
        configure?.Invoke(child);
        panel.AddChild(child);
        return panel;
    }

    /// <summary>
    /// Adds <paramref name="child"/> to <paramref name="panel"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="child"/>
    /// so it can be captured for later reference.
    /// </summary>
    public static TChild AddChild<TChild>(this UIStackPanel panel, TChild child, Action<TChild>? configure = null) where TChild : IUIComponent
    {
        configure?.Invoke(child);
        panel.AddChild((IUIComponent)child);
        return child;
    }

    /// <summary>
    /// Adds <paramref name="child"/> to <paramref name="grid"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="grid"/>
    /// for further chaining.
    /// </summary>
    public static UIGrid With<TChild>(this UIGrid grid, TChild child, Action<TChild>? configure = null) where TChild : IUIComponent
    {
        configure?.Invoke(child);
        grid.AddChild(child);
        return grid;
    }

    /// <summary>
    /// Adds <paramref name="child"/> to <paramref name="grid"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="child"/>
    /// so it can be captured for later reference.
    /// </summary>
    public static TChild AddChild<TChild>(this UIGrid grid, TChild child, Action<TChild>? configure = null) where TChild : IUIComponent
    {
        configure?.Invoke(child);
        grid.AddChild((IUIComponent)child);
        return child;
    }

    /// <summary>
    /// Adds <paramref name="component"/> to <paramref name="canvas"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="canvas"/>
    /// for further chaining.
    /// </summary>
    public static UICanvas With<TComponent>(this UICanvas canvas, TComponent component, Action<TComponent>? configure = null) where TComponent : IUIComponent
    {
        configure?.Invoke(component);
        canvas.Add(component);
        return canvas;
    }

    /// <summary>
    /// Adds <paramref name="component"/> to <paramref name="canvas"/>, optionally running
    /// <paramref name="configure"/> against it first, and returns <paramref name="component"/>
    /// so it can be captured for later reference.
    /// </summary>
    public static TComponent AddComponent<TComponent>(this UICanvas canvas, TComponent component, Action<TComponent>? configure = null) where TComponent : IUIComponent
    {
        configure?.Invoke(component);
        canvas.Add((IUIComponent)component);
        return component;
    }
}
