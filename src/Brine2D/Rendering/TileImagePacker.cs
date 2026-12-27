namespace Brine2D.Rendering;

internal static class TileImagePacker
{
    public const int DefaultMaxWidth = 2048;

    /// <summary>
    /// Arranges images into rows (tallest first) inside an atlas at most
    /// <paramref name="maxWidth"/> wide, leaving <paramref name="padding"/> pixels around each image
    /// for edge extrusion. The atlas grows wider than <paramref name="maxWidth"/> only when a single
    /// padded image does not fit.
    /// </summary>
    /// <returns>
    /// The top-left corner of each image's pixels (padding excluded), in the same order as
    /// <paramref name="sizes"/>, plus the atlas dimensions.
    /// </returns>
    public static (int X, int Y)[] Pack(
        IReadOnlyList<(int Width, int Height)> sizes,
        int padding,
        int maxWidth,
        out int atlasWidth,
        out int atlasHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxWidth, 0);

        var positions = new (int X, int Y)[sizes.Count];
        var order = Enumerable.Range(0, sizes.Count)
            .OrderByDescending(i => sizes[i].Height)
            .ThenBy(i => i)
            .ToArray();

        int cursorX = 0;
        int cursorY = 0;
        int rowHeight = 0;
        atlasWidth = 0;

        foreach (var index in order)
        {
            int cellWidth = sizes[index].Width + 2 * padding;
            int cellHeight = sizes[index].Height + 2 * padding;

            if (cursorX > 0 && cursorX + cellWidth > maxWidth)
            {
                cursorY += rowHeight;
                cursorX = 0;
                rowHeight = 0;
            }

            positions[index] = (cursorX + padding, cursorY + padding);
            cursorX += cellWidth;
            rowHeight = Math.Max(rowHeight, cellHeight);
            atlasWidth = Math.Max(atlasWidth, cursorX);
        }

        atlasHeight = cursorY + rowHeight;
        return positions;
    }
}
