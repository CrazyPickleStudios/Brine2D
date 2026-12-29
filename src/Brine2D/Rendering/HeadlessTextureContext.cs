namespace Brine2D.Rendering;

/// <summary>
/// Texture context for headless mode. Creates size-only textures and never reads the surface it is given.
/// </summary>
internal sealed class HeadlessTextureContext : ITextureContext
{
    public ITexture CreateTextureFromSurface(nint surface, int width, int height, TextureScaleMode scaleMode)
        => new HeadlessTexture($"surface:{width}x{height}", width, height, scaleMode);

    public ITexture CreateBlankTexture(int width, int height, TextureScaleMode scaleMode)
        => new HeadlessTexture($"created:{width}x{height}", width, height, scaleMode);

    public void ReleaseTexture(ITexture texture) => texture?.Dispose();
}
