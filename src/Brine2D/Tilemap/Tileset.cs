namespace Brine2D.Tilemap;

/// <summary>One image of an image-collection tileset.</summary>
/// <param name="Path">Absolute path to the image file.</param>
/// <param name="Width">Image width in pixels.</param>
/// <param name="Height">Image height in pixels.</param>
public readonly record struct TileImage(string Path, int Width, int Height);

public class Tileset
{
    public string Name { get; set; } = string.Empty;

    public string ImagePath { get; set; } = string.Empty;

    public int TileWidth { get; set; }

    public int TileHeight { get; set; }

    /// <summary>Number of tile columns in the sheet. 0 for image-collection tilesets.</summary>
    public int Columns { get; set; }

    public int Rows { get; set; }

    /// <summary>First GID — the offset Tiled applies when this tileset appears in a multi-tileset map.</summary>
    public int FirstGid { get; set; } = 1;

    /// <summary>Pixel gap between adjacent tiles in the sheet. Prevents texture bleeding on non-power-of-two tiles.</summary>
    public int Spacing { get; set; }

    /// <summary>Pixel inset from the image edge to the first tile.</summary>
    public int Margin { get; set; }

    /// <summary>Per-tile properties keyed by GID. Only tiles with properties in Tiled are present.</summary>
    public Dictionary<int, TileProperties> TileProperties { get; set; } = new();

    /// <summary>Tile animations keyed by GID. Only tiles with animations in Tiled are present.</summary>
    public Dictionary<int, TileAnimation> Animations { get; set; } = new();

    public Dictionary<string, string> CustomProperties { get; set; } = new();

    /// <summary>Per-tile images keyed by GID. Only present for image-collection tilesets (a separate image per tile).</summary>
    public Dictionary<int, TileImage> TileImages { get; set; } = new();

    /// <summary>True when this tileset is a Tiled "collection of images" rather than a single sheet.</summary>
    public bool IsImageCollection => string.IsNullOrEmpty(ImagePath) && TileImages.Count > 0;

    /// <summary>Returns the source rect for a GID in the tileset texture, accounting for spacing and margin. Returns a zero rect for GID 0 or image-collection tilesets.</summary>
    public (int x, int y, int width, int height) GetTileSourceRect(int tileId)
    {
        if (tileId == 0) return (0, 0, 0, 0);
        if (Columns == 0) return (0, 0, 0, 0);

        var localId = tileId - FirstGid;
        var column = localId % Columns;
        var row = localId / Columns;

        return (
            Margin + column * (TileWidth + Spacing),
            Margin + row * (TileHeight + Spacing),
            TileWidth,
            TileHeight
        );
    }

    /// <summary>
    /// Returns the source rect for a GID in a texture produced by <see cref="Brine2D.Rendering.ITilesetTextureLoader"/>
    /// with the given <paramref name="extrude"/>: a tight grid of cells, each tile inset by <paramref name="extrude"/> pixels.
    /// </summary>
    public (int x, int y, int width, int height) GetPaddedTileSourceRect(int tileId, int extrude)
    {
        if (extrude <= 0) return GetTileSourceRect(tileId);
        if (tileId == 0 || Columns == 0) return (0, 0, 0, 0);

        var localId = tileId - FirstGid;
        var column = localId % Columns;
        var row = localId / Columns;

        return (
            column * (TileWidth + 2 * extrude) + extrude,
            row * (TileHeight + 2 * extrude) + extrude,
            TileWidth,
            TileHeight
        );
    }
}