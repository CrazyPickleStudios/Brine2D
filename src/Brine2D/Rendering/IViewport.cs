using System.Numerics;

namespace Brine2D.Rendering;

/// <summary>
/// Describes the game's drawing area and converts positions between window space and game space.
/// </summary>
/// <remarks>
/// <para>
/// Without a fixed resolution (the default) the game draws at the window size and every conversion
/// returns its input unchanged. When a fixed resolution is configured with <c>AddLetterbox</c>,
/// the game is always drawn at that design resolution and then scaled into the window, so a
/// position reported by the operating system (window space) differs from the position the game
/// draws at (game space). <see cref="WindowToDesign"/> and <see cref="DesignToWindow"/> convert
/// between the two, including letterbox or pillarbox bars and high pixel density displays.
/// </para>
/// <para>
/// <see cref="Input.IInputContext.MousePosition"/> already reports game space, so most games only
/// need this interface to read the design size, change the scale mode, or convert other window
/// positions.
/// </para>
/// </remarks>
public interface IViewport
{
    /// <summary>
    /// Gets whether the game is drawn at a fixed design resolution and scaled to the window.
    /// </summary>
    bool IsFixedResolution { get; }

    /// <summary>
    /// Gets the width of the area the game draws in. The fixed design width when
    /// <see cref="IsFixedResolution"/> is true, otherwise the window width.
    /// </summary>
    int DesignWidth { get; }

    /// <summary>
    /// Gets the height of the area the game draws in. The fixed design height when
    /// <see cref="IsFixedResolution"/> is true, otherwise the window height.
    /// </summary>
    int DesignHeight { get; }

    /// <summary>
    /// Gets the size of the area the game draws in.
    /// </summary>
    Vector2 DesignSize { get; }

    /// <summary>
    /// Gets or sets how the fixed-resolution image is scaled to the window. Changes apply on the
    /// next frame. Has no effect unless <see cref="IsFixedResolution"/> is true.
    /// </summary>
    ViewportScaleMode ScaleMode { get; set; }

    /// <summary>
    /// Gets or sets the filter used when the fixed-resolution image is scaled to the window. Changes
    /// apply on the next frame. Has no effect unless <see cref="IsFixedResolution"/> is true.
    /// </summary>
    ViewportScaleFilter ScaleFilter { get; set; }

    /// <summary>
    /// Gets the current placement of the game image inside the window.
    /// </summary>
    ViewportLayout Layout { get; }

    /// <summary>
    /// Converts a position in window coordinates, such as one reported by the operating system, to
    /// game coordinates. The result lies outside <c>[0, DesignSize)</c> when the position is over a
    /// letterbox or pillarbox bar; use <see cref="TryWindowToDesign"/> to detect that.
    /// </summary>
    Vector2 WindowToDesign(Vector2 windowPosition);

    /// <summary>
    /// Converts a position in game coordinates to window coordinates.
    /// </summary>
    Vector2 DesignToWindow(Vector2 designPosition);

    /// <summary>
    /// Converts a movement in window coordinates to a movement in game units.
    /// </summary>
    Vector2 WindowToDesignDelta(Vector2 windowDelta);

    /// <summary>
    /// Converts a window position to game coordinates, returning false when the position is over a
    /// letterbox or pillarbox bar instead of the game image.
    /// </summary>
    bool TryWindowToDesign(Vector2 windowPosition, out Vector2 designPosition);
}
