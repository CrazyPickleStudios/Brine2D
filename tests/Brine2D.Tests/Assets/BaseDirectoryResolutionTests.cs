using Brine2D.Animation;
using Brine2D.Assets;
using Brine2D.Hosting;
using Brine2D.Rendering;
using Brine2D.Tilemap;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Brine2D.Tests.Assets;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WorkingDirectoryCollection
{
    public const string Name = "WorkingDirectory";
}

[Collection(WorkingDirectoryCollection.Name)]
public sealed class BaseDirectoryResolutionTests : IDisposable
{
    private const string MapJson = """
        {
            "orientation": "orthogonal", "renderorder": "right-down",
            "width": 4, "height": 4, "tilewidth": 16, "tileheight": 16,
            "layers": [{ "name": "Ground", "type": "tilelayer", "width": 4, "height": 4,
                         "data": [0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0], "visible": true, "opacity": 1.0 }],
            "tilesets": [{"firstgid":1,"image":"t.png","tilewidth":16,"tileheight":16,"columns":4,"tilecount":16}]
        }
        """;

    private const string AsepriteJson = """
        {"frames":[{"frame":{"x":0,"y":0,"w":16,"h":16},"duration":100}],"meta":{"frameTags":[]}}
        """;

    private readonly string _originalWorkingDirectory = Environment.CurrentDirectory;
    private readonly string _baseDirectoryFolder;
    private readonly string _elsewhere;

    public BaseDirectoryResolutionTests()
    {
        var unique = $"Brine2D_BaseDir_{Guid.NewGuid():N}";
        _baseDirectoryFolder = Path.Combine(AppContext.BaseDirectory, unique);
        _elsewhere = Path.Combine(Path.GetTempPath(), unique);
        Directory.CreateDirectory(_baseDirectoryFolder);
        Directory.CreateDirectory(_elsewhere);
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _originalWorkingDirectory;
        Directory.Delete(_baseDirectoryFolder, recursive: true);
        Directory.Delete(_elsewhere, recursive: true);
    }

    [Fact]
    public async Task TmjLoader_RelativePath_ResolvesAgainstBaseDirectoryNotWorkingDirectory()
    {
        File.WriteAllText(Path.Combine(_baseDirectoryFolder, "Level.tmj"), MapJson);
        Environment.CurrentDirectory = _elsewhere;
        var relative = Path.Combine(Path.GetFileName(_baseDirectoryFolder), "Level.tmj");

        var tilemap = await new TmjLoader().LoadAsync(relative);

        tilemap.Width.Should().Be(4);
    }

    [Fact]
    public async Task TmjLoader_RelativePath_IsNotResolvedAgainstWorkingDirectory()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "OnlyHere.tmj"), MapJson);
        Environment.CurrentDirectory = _elsewhere;

        var act = () => new TmjLoader().LoadAsync("OnlyHere.tmj");

        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task TmjLoader_WithBasePathOption_ResolvesRelativePathAgainstIt()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "Level.tmj"), MapJson);
        Environment.CurrentDirectory = _originalWorkingDirectory;
        var loader = new TmjLoader(assetOptions: new AssetOptions { BasePath = _elsewhere });

        var tilemap = await loader.LoadAsync("Level.tmj");

        tilemap.Width.Should().Be(4);
    }

    [Fact]
    public async Task TmjLoader_WithRelativeBasePathOption_ResolvesAgainstBaseDirectory()
    {
        File.WriteAllText(Path.Combine(_baseDirectoryFolder, "Level.tmj"), MapJson);
        var options = new AssetOptions { BasePath = Path.GetFileName(_baseDirectoryFolder) };

        var tilemap = await new TmjLoader(assetOptions: options).LoadAsync("Level.tmj");

        tilemap.Width.Should().Be(4);
    }

    [Fact]
    public async Task TilemapLoaderFromContainer_UsesRegisteredAssetOptionsBasePath()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "Level.tmj"), MapJson);
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(new AssetOptions { BasePath = _elsewhere })
            .AddTilemapServices();
        await using var provider = services.BuildServiceProvider();

        var tilemap = await provider.GetRequiredService<ITilemapLoader>().LoadAsync("Level.tmj");

        tilemap.Width.Should().Be(4);
    }

    [Fact]
    public async Task AsepriteClipLoader_WithBasePathOption_ResolvesRelativePathAgainstIt()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "hero.json"), AsepriteJson);
        var loader = new AsepriteClipLoader(assetOptions: new AssetOptions { BasePath = _elsewhere });

        var clips = await loader.LoadAsync("hero.json");

        clips.Should().HaveCount(1);
    }

    [Fact]
    public async Task AsepriteClipLoaderFromContainer_UsesBrine2DBasePath()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "hero.json"), AsepriteJson);
        var options = new Brine2DOptions();
        options.Assets.BasePath = _elsewhere;
        var services = new ServiceCollection().AddLogging().AddSingleton(options);
        services.AddBrine2D();
        await using var provider = services.BuildServiceProvider();

        var clips = await provider.GetRequiredService<AsepriteClipLoader>().LoadAsync("hero.json");

        clips.Should().HaveCount(1);
    }

    [Fact]
    public async Task ShaderLoader_RelativePath_ResolvesAgainstBasePath()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "effect.txt"), "x");
        var loader = new SDL3ShaderLoader(
            NullLogger<SDL3ShaderLoader>.Instance,
            NullLoggerFactory.Instance,
            nint.Zero,
            new AssetOptions { BasePath = _elsewhere });

        var act = () => loader.LoadFromFileAsync("effect.txt", ShaderStage.Fragment);

        await act.Should().ThrowAsync<NotSupportedException>();
    }

    [Fact]
    public async Task ShaderLoader_RelativePath_IsNotResolvedAgainstWorkingDirectory()
    {
        File.WriteAllText(Path.Combine(_elsewhere, "effect.txt"), "x");
        Environment.CurrentDirectory = _elsewhere;
        var loader = new SDL3ShaderLoader(NullLogger<SDL3ShaderLoader>.Instance, NullLoggerFactory.Instance, nint.Zero);

        var act = () => loader.LoadFromFileAsync("effect.txt", ShaderStage.Fragment);

        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task TmjLoader_AbsolutePath_IgnoresBasePathOption()
    {
        var absolute = Path.Combine(_elsewhere, "Level.tmj");
        File.WriteAllText(absolute, MapJson);
        var options = new AssetOptions { BasePath = _baseDirectoryFolder };

        var tilemap = await new TmjLoader(assetOptions: options).LoadAsync(absolute);

        tilemap.Height.Should().Be(4);
    }

    [Fact]
    public async Task TmjLoader_AbsolutePath_IgnoresBaseDirectory()
    {
        var absolute = Path.Combine(_elsewhere, "Level.tmj");
        File.WriteAllText(absolute, MapJson);

        var tilemap = await new TmjLoader().LoadAsync(absolute);

        tilemap.Height.Should().Be(4);
    }
}
