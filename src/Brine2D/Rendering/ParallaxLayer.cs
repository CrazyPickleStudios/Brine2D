using System.Numerics;
using Brine2D.Core;

namespace Brine2D.Rendering;

/// <summary>
/// Where a <see cref="ParallaxLayer"/>'s image tiles land for a given view.
/// </summary>
/// <param name="Origin">World position of the top-left corner of tile (0, 0).</param>
/// <param name="TileSize">Size of one tile in world units, after scaling.</param>
/// <param name="FirstColumn">Index of the leftmost visible tile column.</param>
/// <param name="ColumnCount">Number of tile columns to draw.</param>
/// <param name="FirstRow">Index of the topmost visible tile row.</param>
/// <param name="RowCount">Number of tile rows to draw.</param>
public readonly record struct ParallaxPlacement(
    Vector2 Origin,
    Vector2 TileSize,
    int FirstColumn,
    int ColumnCount,
    int FirstRow,
    int RowCount);

/// <summary>
/// One scrolling image in a <see cref="ParallaxBackground"/>.
/// </summary>
/// <remarks>
/// <see cref="ParallaxX"/> and <see cref="ParallaxY"/> are how much of the camera's movement the layer follows.
/// 1 moves with the world, 0 stays fixed on screen, and values in between give the depth effect (distant layers
/// use small values). The layer's top-left is placed at <see cref="Offset"/> when the view's top-left is at the
/// world origin, and tiles are repeated to fill the view along any axis where repeating is on.
/// </remarks>
public sealed class ParallaxLayer
{
    private ITexture _texture;

    /// <summary>
    /// Creates a layer from a texture.
    /// </summary>
    /// <param name="texture">The image to draw.</param>
    /// <param name="parallaxX">Horizontal follow factor. 1 moves with the world, 0 stays fixed on screen.</param>
    /// <param name="parallaxY">Vertical follow factor.</param>
    public ParallaxLayer(ITexture texture, float parallaxX = 1f, float parallaxY = 1f)
    {
        ArgumentNullException.ThrowIfNull(texture);
        _texture = texture;
        ParallaxX = parallaxX;
        ParallaxY = parallaxY;
    }

    /// <summary>
    /// The image drawn by this layer.
    /// </summary>
    public ITexture Texture
    {
        get => _texture;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _texture = value;
        }
    }

    /// <summary>
    /// Horizontal follow factor. 1 moves with the world, 0 stays fixed on screen.
    /// </summary>
    public float ParallaxX { get; set; }

    /// <summary>
    /// Vertical follow factor. 1 moves with the world, 0 stays fixed on screen.
    /// </summary>
    public float ParallaxY { get; set; }

    /// <summary>
    /// Position of the layer's top-left corner when the view's top-left is at the world origin.
    /// </summary>
    public Vector2 Offset { get; set; }

    /// <summary>
    /// Constant drift in world units per second, for clouds or mist. Applied by <see cref="Update(float)"/>.
    /// </summary>
    public Vector2 AutoScroll { get; set; }

    /// <summary>
    /// Accumulated drift from <see cref="AutoScroll"/>.
    /// </summary>
    public Vector2 ScrollOffset { get; set; }

    /// <summary>
    /// Whether the image repeats horizontally to fill the view. On by default.
    /// </summary>
    public bool RepeatX { get; set; } = true;

    /// <summary>
    /// Whether the image repeats vertically to fill the view. Off by default.
    /// </summary>
    public bool RepeatY { get; set; }

    /// <summary>
    /// Uniform scale applied to the image.
    /// </summary>
    public float Scale { get; set; } = 1f;

    /// <summary>
    /// Opacity from 0 (invisible) to 1 (opaque).
    /// </summary>
    public float Opacity { get; set; } = 1f;

    /// <summary>
    /// Colour multiplied with the image.
    /// </summary>
    public Color Tint { get; set; } = Color.White;

    /// <summary>
    /// Whether the layer is drawn.
    /// </summary>
    public bool Visible { get; set; } = true;

    /// <summary>
    /// Advances <see cref="ScrollOffset"/> by <see cref="AutoScroll"/>.
    /// </summary>
    /// <param name="deltaSeconds">Seconds since the last update.</param>
    public void Update(float deltaSeconds)
    {
        if (AutoScroll != Vector2.Zero)
            ScrollOffset += AutoScroll * deltaSeconds;
    }

    /// <summary>
    /// Works out which tiles to draw and where for the given view.
    /// </summary>
    /// <param name="visibleBounds">The world-space rectangle currently on screen, such as <see cref="ICamera.GetVisibleBounds"/>.</param>
    public ParallaxPlacement GetPlacement(Rectangle visibleBounds)
    {
        var tileSize = new Vector2(_texture.Width, _texture.Height) * Scale;
        var origin = new Vector2(
            Offset.X + ScrollOffset.X + visibleBounds.Left * (1f - ParallaxX),
            Offset.Y + ScrollOffset.Y + visibleBounds.Top * (1f - ParallaxY));

        GetTileRange(RepeatX, origin.X, tileSize.X, visibleBounds.Left, visibleBounds.Right, out var firstColumn, out var columns);
        GetTileRange(RepeatY, origin.Y, tileSize.Y, visibleBounds.Top, visibleBounds.Bottom, out var firstRow, out var rows);

        return new ParallaxPlacement(origin, tileSize, firstColumn, columns, firstRow, rows);
    }

    private static void GetTileRange(bool repeat, float origin, float size, float viewStart, float viewEnd, out int first, out int count)
    {
        if (!repeat || size <= 0f)
        {
            first = 0;
            count = size > 0f ? 1 : 0;
            return;
        }

        first = (int)MathF.Floor((viewStart - origin) / size);
        var last = (int)MathF.Ceiling((viewEnd - origin) / size);
        count = Math.Max(1, last - first);
    }
}
