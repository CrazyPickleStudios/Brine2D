using Brine2D.Assets;
using Brine2D.Audio;
using Brine2D.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Brine2D.Tests.Assets;

/// <summary>
/// Opens real files through the asset pipeline. On case-sensitive file systems (Linux CI) these
/// fail if the path reaching the loader is lowercased or loses its leading slash.
/// </summary>
public sealed class AssetCasingFileSystemTests : IAsyncDisposable
{
    private readonly string _directory;
    private readonly ITextureLoader _textureLoader = Substitute.For<ITextureLoader>();
    private readonly ISoundLoader _soundLoader = Substitute.For<ISoundLoader>();
    private readonly AssetCache _cache;

    public AssetCasingFileSystemTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"Brine2D_Casing_{Guid.NewGuid():N}", "Assets", "UI");
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "StartButton.png"), "png");
        File.WriteAllText(Path.Combine(_directory, "PowerUp5.ogg"), "ogg");

        _textureLoader.LoadTextureAsync(Arg.Any<string>(), Arg.Any<TextureScaleMode>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(OpenOrThrow<ITexture>(call.Arg<string>())));
        _soundLoader.LoadSoundAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(OpenOrThrow<ISoundEffect>(call.Arg<string>())));

        _cache = new AssetCache(
            NullLogger<AssetCache>.Instance,
            _textureLoader,
            _soundLoader,
            Substitute.For<IMusicLoader>(),
            Substitute.For<IFontLoader>());
    }

    public async ValueTask DisposeAsync()
    {
        await _cache.DisposeAsync();
        Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(_directory))!, recursive: true);
    }

    [Fact]
    public async Task GetOrLoadTextureAsync_AbsolutePathWithCapitals_OpensTheRealFile()
    {
        var scope = new AssetLoader(_cache, NullLogger<AssetLoader>.Instance);

        var texture = await scope.GetOrLoadTextureAsync(Path.Combine(_directory, "StartButton.png"));

        Assert.NotNull(texture);
    }

    [Fact]
    public async Task GetOrLoadTextureAsync_BackslashAbsolutePath_OpensTheRealFile()
    {
        var scope = new AssetLoader(_cache, NullLogger<AssetLoader>.Instance);
        var path = Path.Combine(_directory, "StartButton.png").Replace('/', '\\');

        var texture = await scope.GetOrLoadTextureAsync(path);

        Assert.NotNull(texture);
    }

    [Fact]
    public async Task GetOrLoadSoundAsync_AbsolutePathWithCapitals_OpensTheRealFile()
    {
        var scope = new AssetLoader(_cache, NullLogger<AssetLoader>.Instance);

        var sound = await scope.GetOrLoadSoundAsync(Path.Combine(_directory, "PowerUp5.ogg"));

        Assert.NotNull(sound);
    }

    [Fact]
    public async Task PreloadAsync_ManifestWithCapitalsInAbsolutePath_OpensTheRealFile()
    {
        var scope = new AssetLoader(_cache, NullLogger<AssetLoader>.Instance);
        var manifest = new ButtonManifest(Path.Combine(_directory, "StartButton.png"));

        await scope.PreloadAsync(manifest);

        Assert.True(manifest.Button.IsLoaded);
    }

    private static T OpenOrThrow<T>(string path) where T : class
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Asset file not found: {path}", path);

        return Substitute.For<T>();
    }

    private sealed class ButtonManifest(string path) : AssetManifest
    {
        public readonly AssetRef<ITexture> Button = Texture(path);
    }
}
