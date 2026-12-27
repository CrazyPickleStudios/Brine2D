namespace Brine2D.Rendering;

/// <summary>
/// A texture built by packing several images together, with the source rectangle of each input image.
/// </summary>
/// <param name="Texture">The packed texture.</param>
/// <param name="Regions">Source rectangle of each input image, in the order the paths were given.</param>
public sealed record TileImageAtlas(ITexture Texture, IReadOnlyList<Core.Rectangle> Regions);

/// <summary>
/// Describes how tiles are laid out in a tileset image.
/// </summary>
/// <param name="TileWidth">Width of one tile in pixels.</param>
/// <param name="TileHeight">Height of one tile in pixels.</param>
/// <param name="Columns">Number of tile columns.</param>
/// <param name="Rows">Number of tile rows.</param>
/// <param name="Margin">Pixel inset from the image edge to the first tile.</param>
/// <param name="Spacing">Pixel gap between adjacent tiles.</param>
public readonly record struct TilesetSheet(
    int TileWidth,
    int TileHeight,
    int Columns,
    int Rows,
    int Margin,
    int Spacing);

/// <summary>
/// Optional capability of an <see cref="ITextureLoader"/>: loading a tileset image with the edge
/// pixels of every tile repeated outward, so sampling slightly outside a tile (fractional camera
/// positions, zoom) never picks up a neighbouring tile.
/// </summary>
/// <remarks>
/// The returned texture is re-laid out as a tight grid of cells, each
/// <c>TileWidth + 2 * extrude</c> by <c>TileHeight + 2 * extrude</c> pixels, with the tile itself
/// inset by <c>extrude</c> pixels and no margin or spacing.
/// <see cref="Brine2D.Tilemap.Tileset.GetPaddedTileSourceRect"/> returns the matching source rectangles.
/// </remarks>
public interface ITilesetTextureLoader
{
    /// <summary>
    /// Loads a tileset image and pads every tile with <paramref name="extrude"/> pixels of its own edge colour.
    /// </summary>
    Task<ITexture> LoadTilesetTextureAsync(
        string path,
        TilesetSheet sheet,
        int extrude,
        TextureScaleMode scaleMode = TextureScaleMode.Nearest,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Packs separate image files (a Tiled image-collection tileset) into one texture, padding each
    /// image with <paramref name="extrude"/> pixels of its own edge colour.
    /// </summary>
    Task<TileImageAtlas> LoadTileImagesAsync(
        IReadOnlyList<string> paths,
        int extrude,
        TextureScaleMode scaleMode = TextureScaleMode.Nearest,
        CancellationToken cancellationToken = default);
}
