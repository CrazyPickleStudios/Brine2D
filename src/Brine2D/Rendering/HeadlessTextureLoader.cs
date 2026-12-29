using System.Threading;
using Brine2D.Assets;

namespace Brine2D.Rendering;

/// <summary>
/// No-op texture loader for headless mode (servers, testing).
/// Returns stub textures without pixels. A texture reports the size read from its file header, so code
/// that lays out or tiles by <see cref="ITexture.Width"/> behaves as it does with a real renderer.
/// A file that is missing or in an unknown format reports <see cref="FallbackSize"/> square instead.
/// </summary>
internal sealed class HeadlessTextureLoader(AssetOptions? assetOptions = null) : ITextureLoader
{
    internal const int FallbackSize = 1;

    public Task<ITexture> LoadTextureAsync(
        string path,
        TextureScaleMode scaleMode = TextureScaleMode.Linear,
        CancellationToken cancellationToken = default)
        => Task.FromResult(LoadTexture(path, scaleMode));

    public ITexture LoadTexture(string path, TextureScaleMode scaleMode = TextureScaleMode.Linear)
    {
        int width = FallbackSize;
        int height = FallbackSize;

        if (ImageHeaderReader.TryReadSize(AssetPaths.Resolve(path, assetOptions), out var fileWidth, out var fileHeight))
        {
            width = fileWidth;
            height = fileHeight;
        }

        return new HeadlessTexture(path, width, height, scaleMode);
    }

    public ITexture CreateTexture(int width, int height, TextureScaleMode scaleMode = TextureScaleMode.Linear)
        => new HeadlessTexture($"created:{width}x{height}", width, height, scaleMode);

    public void UnloadTexture(ITexture texture) => texture?.Dispose();

    public void Dispose() { }
}