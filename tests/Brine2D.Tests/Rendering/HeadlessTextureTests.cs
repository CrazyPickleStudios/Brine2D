using Brine2D.Assets;
using Brine2D.Core;
using Brine2D.Hosting;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL;
using Brine2D.Rendering.TextureAtlas;
using Microsoft.Extensions.DependencyInjection;

namespace Brine2D.Tests.Rendering;

public sealed class HeadlessTextureTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "brine2d-headless-" + Guid.NewGuid().ToString("N"));

    public HeadlessTextureTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void LoadTexture_ExistingFile_ReportsItsSize()
    {
        var path = WriteImage("hero.png", 48, 32);
        var loader = new HeadlessTextureLoader();

        var texture = loader.LoadTexture(path);

        Assert.Equal((48, 32), (texture.Width, texture.Height));
    }

    [Fact]
    public async Task LoadTextureAsync_ExistingFile_ReportsItsSize()
    {
        var path = WriteImage("hero.png", 48, 32);
        var loader = new HeadlessTextureLoader();

        var texture = await loader.LoadTextureAsync(path);

        Assert.Equal((48, 32), (texture.Width, texture.Height));
    }

    [Fact]
    public void LoadTexture_RelativePath_ResolvesAgainstAssetBasePath()
    {
        WriteImage("hero.png", 48, 32);
        var loader = new HeadlessTextureLoader(new AssetOptions { BasePath = _directory });

        var texture = loader.LoadTexture("hero.png");

        Assert.Equal((48, 32), (texture.Width, texture.Height));
    }

    [Fact]
    public void LoadTexture_MissingFile_ReportsFallbackSizeSoLayoutLoopsEnd()
    {
        var loader = new HeadlessTextureLoader();

        var texture = loader.LoadTexture("does-not-exist.png");

        Assert.Equal((HeadlessTextureLoader.FallbackSize, HeadlessTextureLoader.FallbackSize), (texture.Width, texture.Height));
        Assert.True(texture.Width > 0 && texture.Height > 0);
    }

    [Fact]
    public void LoadTexture_UnknownFormat_ReportsFallbackSize()
    {
        var path = Path.Combine(_directory, "data.png");
        File.WriteAllBytes(path, new byte[64]);
        var loader = new HeadlessTextureLoader();

        var texture = loader.LoadTexture(path);

        Assert.Equal((HeadlessTextureLoader.FallbackSize, HeadlessTextureLoader.FallbackSize), (texture.Width, texture.Height));
    }

    [Fact]
    public void CreateTexture_ReportsRequestedSize()
    {
        var texture = new HeadlessTextureLoader().CreateTexture(64, 16);

        Assert.Equal((64, 16), (texture.Width, texture.Height));
    }

    [Fact]
    public void TextureContext_BlankTexture_ReportsRequestedSize()
    {
        var texture = new HeadlessTextureContext().CreateBlankTexture(128, 32, TextureScaleMode.Nearest);

        Assert.Equal((128, 32), (texture.Width, texture.Height));
    }

    [Fact]
    public async Task HeadlessGame_ResolvesAtlasBuilderAndTextureContext()
    {
        var builder = GameApplication.CreateBuilder().Configure(o => o.Headless = true);
        builder.Services.AddTextureAtlasing();
        await using var game = builder.Build();

        Assert.NotNull(game.Services.GetService<ITextureContext>());
        Assert.NotNull(game.Services.GetService<ITextureAtlasBuilder>());
        Assert.NotNull(game.Services.GetService<Func<ITextureAtlasBuilder>>());
    }

    [Fact]
    public async Task HeadlessGame_BuildsAtlasWithRealRegionSizes()
    {
        WriteImage("sprites/a.png", 16, 16);
        WriteImage("sprites/b.png", 32, 8);
        var builder = GameApplication.CreateBuilder().Configure(o =>
        {
            o.Headless = true;
            o.Assets.BasePath = _directory;
        });
        builder.Services.AddTextureAtlasing(o => o.Padding = 0);
        await using var game = builder.Build();

        var atlas = await game.Services.GetRequiredService<ITextureAtlasBuilder>()
            .AddFolder("sprites")
            .BuildAsync();

        Assert.Equal(2, atlas.TotalRegionCount);
        Assert.Equal((16, 16), (atlas.GetRegion("a").OriginalWidth, atlas.GetRegion("a").OriginalHeight));
        Assert.Equal((32, 8), (atlas.GetRegion("b").OriginalWidth, atlas.GetRegion("b").OriginalHeight));
        Assert.True(atlas.Atlases[0].Texture.Width >= 48);
        Assert.True(atlas.Atlases[0].Texture.Height >= 16);
    }

    [Fact]
    public async Task HeadlessGame_AtlasWithMissingFiles_ThrowsLikeTheRealBuilder()
    {
        var builder = GameApplication.CreateBuilder().Configure(o =>
        {
            o.Headless = true;
            o.Assets.BasePath = _directory;
        });
        builder.Services.AddTextureAtlasing();
        await using var game = builder.Build();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            game.Services.GetRequiredService<ITextureAtlasBuilder>().AddTexture("missing.png").BuildAsync());
    }

    [Fact]
    public async Task HeadlessGame_AtlasWithExistingFileInUnknownFormat_UsesFallbackRegionSize()
    {
        File.WriteAllBytes(Path.Combine(_directory, "odd.xyz"), new byte[64]);
        var builder = GameApplication.CreateBuilder().Configure(o =>
        {
            o.Headless = true;
            o.Assets.BasePath = _directory;
        });
        builder.Services.AddTextureAtlasing();
        await using var game = builder.Build();

        var atlas = await game.Services.GetRequiredService<ITextureAtlasBuilder>()
            .AddTexture("odd.xyz")
            .BuildAsync();

        var region = atlas.GetRegion("odd");
        Assert.Equal((HeadlessTextureLoader.FallbackSize, HeadlessTextureLoader.FallbackSize), (region.OriginalWidth, region.OriginalHeight));
    }

    [Fact]
    public async Task HeadlessGame_AtlasOfWebPFiles_UsesRealRegionSizes()
    {
        File.WriteAllBytes(Path.Combine(_directory, "a.webp"), ImageHeaders.WebPLossless(24, 12));
        var builder = GameApplication.CreateBuilder().Configure(o =>
        {
            o.Headless = true;
            o.Assets.BasePath = _directory;
        });
        builder.Services.AddTextureAtlasing();
        await using var game = builder.Build();

        var atlas = await game.Services.GetRequiredService<ITextureAtlasBuilder>()
            .AddTexture("a.webp")
            .BuildAsync();

        var region = atlas.GetRegion("a");
        Assert.Equal((24, 12), (region.OriginalWidth, region.OriginalHeight));
    }
    private string WriteImage(string relativePath, int width, int height)
    {
        var path = Path.Combine(_directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ImageHeaders.Png(width, height));
        return path;
    }
}
