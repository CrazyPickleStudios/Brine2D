namespace Brine2D.Rendering;

/// <summary>
/// Texture stand-in for headless mode. It has a size but no pixels.
/// </summary>
internal sealed class HeadlessTexture(string name, int width, int height, TextureScaleMode scaleMode) : ITexture
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public string Name { get; } = name;
    public bool IsLoaded => true;
    public TextureScaleMode ScaleMode { get; } = scaleMode;
    public int SortKey { get; } = ITexture.NextSortKey();
    public void Dispose() { }
}
