namespace Brine2D.Rendering;

internal static class TilesetPadder
{
    private const int BytesPerPixel = 4;

    /// <summary>
    /// Rebuilds a tileset image as a tight grid of cells, each tile surrounded by
    /// <paramref name="extrude"/> pixels copied from its own outermost rows and columns.
    /// Tiles that fall outside the source image are left transparent.
    /// </summary>
    /// <param name="source">Source pixels, four bytes per pixel, rows tightly packed.</param>
    public static byte[] Pad(
        ReadOnlySpan<byte> source,
        int sourceWidth,
        int sourceHeight,
        TilesetSheet sheet,
        int extrude,
        out int width,
        out int height)
    {
        if (extrude < 0)
            throw new ArgumentOutOfRangeException(nameof(extrude));
        if (sheet.TileWidth <= 0 || sheet.TileHeight <= 0 || sheet.Columns <= 0 || sheet.Rows <= 0)
            throw new ArgumentException("Tile size, columns and rows must be positive.", nameof(sheet));
        if (source.Length < sourceWidth * sourceHeight * BytesPerPixel)
            throw new ArgumentException("Source buffer is smaller than the stated dimensions.", nameof(source));

        int cellWidth = sheet.TileWidth + 2 * extrude;
        int cellHeight = sheet.TileHeight + 2 * extrude;
        width = cellWidth * sheet.Columns;
        height = cellHeight * sheet.Rows;

        var result = new byte[width * height * BytesPerPixel];

        for (int row = 0; row < sheet.Rows; row++)
        {
            int sourceTop = sheet.Margin + row * (sheet.TileHeight + sheet.Spacing);
            if (sourceTop + sheet.TileHeight > sourceHeight)
                continue;

            for (int column = 0; column < sheet.Columns; column++)
            {
                int sourceLeft = sheet.Margin + column * (sheet.TileWidth + sheet.Spacing);
                if (sourceLeft + sheet.TileWidth > sourceWidth)
                    continue;

                int cellLeft = column * cellWidth;
                int cellTop = row * cellHeight;

                for (int y = 0; y < cellHeight; y++)
                {
                    int sy = sourceTop + Math.Clamp(y - extrude, 0, sheet.TileHeight - 1);
                    int destRow = (cellTop + y) * width;

                    for (int x = 0; x < cellWidth; x++)
                    {
                        int sx = sourceLeft + Math.Clamp(x - extrude, 0, sheet.TileWidth - 1);
                        int s = (sy * sourceWidth + sx) * BytesPerPixel;
                        int d = (destRow + cellLeft + x) * BytesPerPixel;
                        source.Slice(s, BytesPerPixel).CopyTo(result.AsSpan(d, BytesPerPixel));
                    }
                }
            }
        }

        return result;
    }
}
