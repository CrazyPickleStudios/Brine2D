using System.Numerics;
using Brine2D.Core;

namespace Brine2D.Rendering;

/// <summary>
/// A stack of <see cref="ParallaxLayer"/>s drawn back to front, for scrolling backgrounds with depth.
/// </summary>
/// <remarks>
/// Draw it in the world-space pass, with the camera active, before your sprites. Layers are drawn in the order
/// they were added, so add the farthest one first.
/// </remarks>
public sealed class ParallaxBackground
{
    private readonly List<ParallaxLayer> _layers = [];

    /// <summary>
    /// The layers, farthest first.
    /// </summary>
    public IReadOnlyList<ParallaxLayer> Layers => _layers;

    /// <summary>
    /// Adds a layer in front of the existing ones.
    /// </summary>
    /// <param name="layer">The layer to add.</param>
    /// <returns>This background, for chaining.</returns>
    public ParallaxBackground Add(ParallaxLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        _layers.Add(layer);
        return this;
    }

    /// <summary>
    /// Adds a layer built from a texture in front of the existing ones.
    /// </summary>
    /// <param name="texture">The image to draw.</param>
    /// <param name="parallaxX">Horizontal follow factor. 1 moves with the world, 0 stays fixed on screen.</param>
    /// <param name="parallaxY">Vertical follow factor.</param>
    /// <returns>The new layer, so you can adjust it further.</returns>
    public ParallaxLayer AddLayer(ITexture texture, float parallaxX = 1f, float parallaxY = 1f)
    {
        var layer = new ParallaxLayer(texture, parallaxX, parallaxY);
        _layers.Add(layer);
        return layer;
    }

    /// <summary>
    /// Removes a layer.
    /// </summary>
    /// <param name="layer">The layer to remove.</param>
    /// <returns>True if the layer was present.</returns>
    public bool Remove(ParallaxLayer layer) => _layers.Remove(layer);

    /// <summary>
    /// Removes every layer.
    /// </summary>
    public void Clear() => _layers.Clear();

    /// <summary>
    /// Advances layers that drift on their own.
    /// </summary>
    /// <param name="deltaSeconds">Seconds since the last update.</param>
    public void Update(float deltaSeconds)
    {
        foreach (var layer in _layers)
            layer.Update(deltaSeconds);
    }

    /// <summary>
    /// Advances layers that drift on their own by the frame's elapsed time.
    /// </summary>
    /// <param name="gameTime">The current frame timing.</param>
    public void Update(GameTime gameTime) => Update((float)gameTime.DeltaTime);

    /// <summary>
    /// Draws every visible layer for the camera's current view.
    /// </summary>
    /// <param name="context">The draw context for the world-space pass.</param>
    /// <param name="camera">The active camera.</param>
    public void Draw(IDrawContext context, ICamera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        Draw(context, camera.GetVisibleBounds());
    }

    /// <summary>
    /// Draws every visible layer for the given view.
    /// </summary>
    /// <param name="context">The draw context for the world-space pass.</param>
    /// <param name="visibleBounds">The world-space rectangle currently on screen.</param>
    public void Draw(IDrawContext context, Rectangle visibleBounds)
    {
        ArgumentNullException.ThrowIfNull(context);

        foreach (var layer in _layers)
        {
            if (!layer.Visible || layer.Opacity <= 0f)
                continue;

            var placement = layer.GetPlacement(visibleBounds);
            if (placement.ColumnCount == 0 || placement.RowCount == 0)
                continue;

            var tint = layer.Tint.WithAlpha((byte)Math.Clamp(layer.Tint.A * layer.Opacity, 0f, 255f));
            var scale = new Vector2(layer.Scale);

            for (var row = 0; row < placement.RowCount; row++)
            for (var column = 0; column < placement.ColumnCount; column++)
            {
                var position = new Vector2(
                    placement.Origin.X + (placement.FirstColumn + column) * placement.TileSize.X,
                    placement.Origin.Y + (placement.FirstRow + row) * placement.TileSize.Y);

                context.DrawTexture(layer.Texture, position, null, Vector2.Zero, 0f, scale, tint);
            }
        }
    }
}
