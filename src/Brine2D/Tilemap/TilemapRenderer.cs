using Brine2D.Core;
using Brine2D.Rendering;
using Brine2D.Tilemap;
using System.Numerics;

namespace Brine2D.Rendering;

public class TilemapRenderer : IDisposable
{
    private bool _disposed;
    private readonly Dictionary<string, ITexture> _tilesetTextures = new();
    private readonly Dictionary<string, int> _tilesetExtrude = new();
    private readonly Dictionary<string, (ITexture Texture, Rectangle Source)> _tileImages = new();
    private readonly HashSet<ITexture> _tileImageTextures = new();
    private readonly SpriteBatcher _batcher = new();

    /// <summary>
    /// Pixels of edge colour repeated around every tile when a tileset is loaded, which stops
    /// neighbouring tiles bleeding into each other at fractional camera positions or zoom levels.
    /// Set to 0 to use the tileset image as authored. Applies to tilesets loaded after the change,
    /// and only when the texture loader implements <see cref="ITilesetTextureLoader"/>.
    /// Defaults to 1.
    /// </summary>
    public int TilesetExtrude { get; set; } = 1;

    public async Task LoadTilesetAsync(Tilemap.Tilemap tilemap, ITextureLoader textureLoader, CancellationToken cancellationToken = default)
    {
        foreach (var tileset in tilemap.Tilesets)
        {
            if (tileset.IsImageCollection)
            {
                await LoadTileImagesAsync(tileset, textureLoader, cancellationToken);
                continue;
            }

            if (string.IsNullOrEmpty(tileset.ImagePath) || _tilesetTextures.ContainsKey(tileset.ImagePath))
                continue;

            ITexture texture;
            var extrude = 0;

            if (TilesetExtrude > 0 && tileset.Columns > 0 && textureLoader is ITilesetTextureLoader paddingLoader)
            {
                extrude = TilesetExtrude;
                var sheet = new TilesetSheet(
                    tileset.TileWidth, tileset.TileHeight, tileset.Columns, tileset.Rows, tileset.Margin, tileset.Spacing);
                texture = await paddingLoader.LoadTilesetTextureAsync(
                    tileset.ImagePath, sheet, extrude, TextureScaleMode.Nearest, cancellationToken);
            }
            else
            {
                texture = await textureLoader.LoadTextureAsync(
                    tileset.ImagePath,
                    TextureScaleMode.Nearest,
                    cancellationToken);
            }

            _tilesetExtrude[tileset.ImagePath] = extrude;
            _tilesetTextures[tileset.ImagePath] = texture;
        }
    }

    private async Task LoadTileImagesAsync(Tileset tileset, ITextureLoader textureLoader, CancellationToken cancellationToken)
    {
        var images = tileset.TileImages.Values
            .Where(i => !_tileImages.ContainsKey(i.Path))
            .GroupBy(i => i.Path)
            .Select(g => g.First())
            .ToList();

        if (images.Count == 0)
            return;

        if (textureLoader is ITilesetTextureLoader packingLoader)
        {
            var atlas = await packingLoader.LoadTileImagesAsync(
                images.Select(i => i.Path).ToList(),
                Math.Max(0, TilesetExtrude),
                TextureScaleMode.Nearest,
                cancellationToken);

            _tileImageTextures.Add(atlas.Texture);
            for (int i = 0; i < images.Count; i++)
                _tileImages[images[i].Path] = (atlas.Texture, atlas.Regions[i]);

            return;
        }

        foreach (var image in images)
        {
            var texture = await textureLoader.LoadTextureAsync(image.Path, TextureScaleMode.Nearest, cancellationToken);
            _tileImageTextures.Add(texture);
            _tileImages[image.Path] = (texture, new Rectangle(0, 0, image.Width, image.Height));
        }
    }

    public void Render(Tilemap.Tilemap tilemap, IRenderer renderer, ICamera? camera = null, TilemapAnimator? animator = null, Vector2 positionOffset = default)
    {
        if (tilemap.Tilesets.Count == 0) return;

        foreach (var layer in tilemap.Layers)
        {
            if (!layer.Visible) continue;

            var visibleRect = GetVisibleTileRange(tilemap, camera, layer.OffsetX + positionOffset.X, layer.OffsetY + positionOffset.Y, layer.ParallaxX, layer.ParallaxY);
            var layerTint = layer.TintColor.WithAlpha((byte)(layer.TintColor.A / 255f * layer.Opacity * 255f));
            byte layerDepth = layer.ZOrder;

            // Parallax shifts the layer's world origin relative to the camera.
            var parallaxShiftX = camera != null ? camera.Position.X * (1f - layer.ParallaxX) : 0f;
            var parallaxShiftY = camera != null ? camera.Position.Y * (1f - layer.ParallaxY) : 0f;

            for (int y = visibleRect.minY; y <= visibleRect.maxY; y++)
            {
                for (int x = visibleRect.minX; x <= visibleRect.maxX; x++)
                {
                    var tile = layer.GetTile(x, y);
                    if (tile.IsEmpty) continue;

                    var tileset = tilemap.ResolveTileset(tile.Id);
                    if (tileset == null) continue;

                    var displayGid = animator != null ? animator.ResolveGid(tile.Id) : tile.Id;

                    ITexture texture;
                    Rectangle sourceRect;
                    float drawYOffset = 0f;

                    if (tileset.IsImageCollection)
                    {
                        if (!tileset.TileImages.TryGetValue(displayGid, out var tileImage) ||
                            !_tileImages.TryGetValue(tileImage.Path, out var entry))
                            continue;

                        texture = entry.Texture;
                        sourceRect = entry.Source;
                        // Tiled anchors collection images to the bottom-left of the cell.
                        drawYOffset = tilemap.TileHeight - sourceRect.Height;
                    }
                    else
                    {
                        if (!_tilesetTextures.TryGetValue(tileset.ImagePath, out texture!))
                            continue;

                        var rect = tileset.GetPaddedTileSourceRect(
                            displayGid, _tilesetExtrude.GetValueOrDefault(tileset.ImagePath));
                        sourceRect = new Rectangle(rect.x, rect.y, rect.width, rect.height);
                    }

                    var worldX = x * tilemap.TileWidth + layer.OffsetX + positionOffset.X + parallaxShiftX;
                    var worldY = y * tilemap.TileHeight + layer.OffsetY + positionOffset.Y + parallaxShiftY + drawYOffset;

                    // Tiled diagonal-flip combos in Y-down screen space (CCW-positive angles):
                    //   H+D = 90° CW,  V+D = 90° CCW,  H+V+D = 90° CW + H flip,  D alone = transpose
                    float rotation = 0f;
                    var flip = SpriteFlip.None;

                    bool h = tile.FlipHorizontal;
                    bool v = tile.FlipVertical;
                    bool d = tile.FlipDiagonal;

                    if (d)
                    {
                        if (h && !v) { rotation = -MathF.PI / 2f; flip = SpriteFlip.None; }
                        else if (!h && v) { rotation = MathF.PI / 2f; flip = SpriteFlip.None; }
                        else if (h && v) { rotation = MathF.PI / 2f; flip = SpriteFlip.Horizontal; }
                        else { rotation = -MathF.PI / 2f; flip = SpriteFlip.Vertical; }
                    }
                    else
                    {
                        if (h) flip |= SpriteFlip.Horizontal;
                        if (v) flip |= SpriteFlip.Vertical;
                    }

                    var origin = d
                        ? new Vector2(sourceRect.Width / 2f, sourceRect.Height / 2f)
                        : Vector2.Zero;

                    _batcher.Draw(
                        texture: texture,
                        position: new Vector2(worldX, worldY),
                        sourceRect: sourceRect,
                        scale: Vector2.One,
                        rotation: rotation,
                        origin: origin,
                        tint: layerTint,
                        layer: layerDepth,
                        flip: flip);
                }
            }
        }

        _batcher.Flush(renderer);
    }

    /// <summary>Returns the inclusive tile index range visible to the camera, accounting for layer offset and parallax.</summary>
    internal (int minX, int minY, int maxX, int maxY) GetVisibleTileRange(
        Tilemap.Tilemap tilemap,
        ICamera? camera,
        float layerOffsetX = 0f,
        float layerOffsetY = 0f,
        float parallaxX = 1f,
        float parallaxY = 1f)
    {
        if (camera == null)
            return (0, 0, tilemap.Width - 1, tilemap.Height - 1);

        // Scale camera position by parallax to get this layer's effective view origin.
        var effectiveCamX = camera.Position.X * parallaxX;
        var effectiveCamY = camera.Position.Y * parallaxY;

        var halfW = camera.ViewportWidth / 2f / camera.Zoom;
        var halfH = camera.ViewportHeight / 2f / camera.Zoom;

        var cameraLeft = effectiveCamX - halfW;
        var cameraTop = effectiveCamY - halfH;
        var cameraRight = effectiveCamX + halfW;
        var cameraBottom = effectiveCamY + halfH;

        var effectiveLeft = cameraLeft - layerOffsetX;
        var effectiveTop = cameraTop - layerOffsetY;
        var effectiveRight = cameraRight - layerOffsetX;
        var effectiveBottom = cameraBottom - layerOffsetY;

        var minX = Math.Max(0, (int)(effectiveLeft / tilemap.TileWidth) - 1);
        var minY = Math.Max(0, (int)(effectiveTop / tilemap.TileHeight) - 1);
        var maxX = Math.Min(tilemap.Width - 1, (int)(effectiveRight / tilemap.TileWidth) + 1);
        var maxY = Math.Min(tilemap.Height - 1, (int)(effectiveBottom / tilemap.TileHeight) + 1);

        return (minX, minY, maxX, maxY);
    }

    public (int TileCount, int DrawCalls) GetBatchStats() =>
        (_batcher.Count, _batcher.EstimatedDrawCalls);

    public void UnloadAll(ITextureLoader textureLoader)
    {
        foreach (var texture in _tilesetTextures.Values)
            textureLoader.UnloadTexture(texture);

        foreach (var texture in _tileImageTextures)
            textureLoader.UnloadTexture(texture);

        _tilesetTextures.Clear();
        _tilesetExtrude.Clear();
        _tileImages.Clear();
        _tileImageTextures.Clear();
    }

    /// <summary>Disposes the sprite batcher. Call <see cref="UnloadAll"/> first to avoid GPU texture leaks.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _batcher.Dispose();
        _tilesetTextures.Clear();
        _tilesetExtrude.Clear();
        _tileImages.Clear();
        _tileImageTextures.Clear();
    }
}