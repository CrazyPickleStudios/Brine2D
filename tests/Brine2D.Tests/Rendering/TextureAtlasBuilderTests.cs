using System.Runtime.InteropServices;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL.TextureAtlas;
using Brine2D.Rendering.TextureAtlas;
using Brine2D.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Brine2D.Tests.Rendering;

public class TextureAtlasBuilderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "brine2d-atlas-" + Guid.NewGuid().ToString("N"));

    public TextureAtlasBuilderTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task BuildAsync_SemiTransparentSprite_PreservesPixelValuesInAtlas()
    {
        var path = WriteSolidPng("glow.png", 0x80C86432);
        var source = ReadDecodedPixel(path);

        Assert.Equal(0x80u, source >> 24);

        uint? atlasPixel = null;
        var textureContext = Substitute.For<ITextureContext>();
        textureContext
            .CreateTextureFromSurface(Arg.Any<nint>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<TextureScaleMode>())
            .Returns(call =>
            {
                atlasPixel = ReadPixel(call.ArgAt<nint>(0), x: 2, y: 2);
                return Substitute.For<ITexture>();
            });

        var builder = CreateBuilder(textureContext, new TextureAtlasOptions { Padding = 2 });

        await builder.AddTexture(path).BuildAsync();

        Assert.Equal(source, atlasPixel);
    }

    [Fact]
    public async Task BuildAsync_SameNameInDifferentFolders_ThrowsInsteadOfSharingOnePicture()
    {
        var first = WriteSolidPng(Path.Combine("a", "icon.png"), 0xFFFF0000);
        var second = WriteSolidPng(Path.Combine("b", "icon.png"), 0xFF0000FF);
        var textureContext = Substitute.For<ITextureContext>();
        var builder = CreateBuilder(textureContext, new TextureAtlasOptions { Padding = 0 });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => builder.AddTexture(first).AddTexture(second).BuildAsync());

        Assert.Contains("icon", exception.Message);
        textureContext.DidNotReceiveWithAnyArgs().CreateTextureFromSurface(default, default, default, default);
    }

    [Fact]
    public async Task BuildAsync_SameFileNameWithExplicitNames_EachRegionHoldsItsOwnPixels()
    {
        var first = WriteSolidPng(Path.Combine("a", "icon.png"), 0xFFFF0000);
        var second = WriteSolidPng(Path.Combine("b", "icon.png"), 0xFF0000FF);
        var capture = new AtlasCapture();
        var builder = CreateBuilder(CreateCapturingContext(capture), new TextureAtlasOptions { Padding = 0 });

        var collection = await builder.AddTexture(first, "red").AddTexture(second, "blue").BuildAsync();

        var red = collection.GetRegion("red").SourceRect;
        var blue = collection.GetRegion("blue").SourceRect;
        Assert.Equal(0xFFFF0000u, capture.PixelAt((int)red.X, (int)red.Y));
        Assert.Equal(0xFF0000FFu, capture.PixelAt((int)blue.X, (int)blue.Y));
    }

    [Fact]
    public async Task BuildAsync_AddFolderRecursive_SameFileNameInSubfolders_GetsFolderQualifiedRegionNames()
    {
        WriteSolidPng(Path.Combine("sprites", "enemies", "slime.png"), 0xFFFF0000);
        WriteSolidPng(Path.Combine("sprites", "pickups", "slime.png"), 0xFF0000FF);
        WriteSolidPng(Path.Combine("sprites", "hero.png"), 0xFF00FF00);
        var capture = new AtlasCapture();
        var builder = CreateBuilder(CreateCapturingContext(capture), new TextureAtlasOptions { Padding = 0 });

        var collection = await builder
            .AddFolder(Path.Combine(_directory, "sprites"), "*.png", recursive: true)
            .BuildAsync();

        Assert.True(collection.ContainsRegion("hero"));
        var enemy = collection.GetRegion("enemies/slime").SourceRect;
        var pickup = collection.GetRegion("pickups/slime").SourceRect;
        Assert.Equal(0xFFFF0000u, capture.PixelAt((int)enemy.X, (int)enemy.Y));
        Assert.Equal(0xFF0000FFu, capture.PixelAt((int)pickup.X, (int)pickup.Y));
    }

    [Theory]
    [InlineData("assets", "assets/hero.png", "hero")]
    [InlineData("assets", "assets/enemies/slime.png", "enemies/slime")]
    [InlineData("assets", "assets/a/b/c.tile.png", "a/b/c.tile")]
    public void GetFolderRegionName_IsRelativePathWithoutExtension(string folder, string file, string expected)
    {
        var actual = TextureAtlasBuilder.GetFolderRegionName(
            folder.Replace('/', Path.DirectorySeparatorChar),
            file.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task BuildAsync_RegionsCanBeFoundByTheirSourcePath()
    {
        var path = WriteSolidPng(Path.Combine("sprites", "enemies", "slime.png"), 0xFFFF0000);
        var builder = CreateBuilder(CreateCapturingContext(new AtlasCapture()), new TextureAtlasOptions { Padding = 0 });

        var collection = await builder.AddTexture(path).BuildAsync();

        var byName = collection.GetRegion("slime");
        Assert.Equal(byName.SourceRect, collection.GetRegion(path).SourceRect);
        Assert.Equal(byName.SourceRect, collection.GetRegion(path.Replace('\\', '/')).SourceRect);
        Assert.True(collection.ContainsRegion(path));
        Assert.False(collection.ContainsRegion(path + "x"));
        Assert.Single(collection.GetAllRegionNames());
    }

    [Fact]
    public async Task BuildAsync_AddFolder_RegionsCanBeFoundByRelativePathConstant()
    {
        WriteSolidPng(Path.Combine("sprites", "hero.png"), 0xFF00FF00);
        var folder = Path.Combine(_directory, "sprites");
        var builder = CreateBuilder(CreateCapturingContext(new AtlasCapture()), new TextureAtlasOptions { Padding = 0 });

        var collection = await builder.AddFolder(folder).BuildAsync();

        var assetPath = (folder + "/hero.png").Replace('\\', '/');
        Assert.True(collection.TryGetRegion(assetPath, out var region));
        Assert.Equal(collection.GetRegion("hero").SourceRect, region!.SourceRect);
    }

    [Theory]
    [InlineData("assets\\sprites\\hero.png", "assets/sprites/hero.png")]
    [InlineData("./assets/hero.png", "assets/hero.png")]
    [InlineData("assets/hero.png", "assets/hero.png")]
    public void NormalizePath_UsesForwardSlashesAndDropsLeadingDot(string input, string expected)
    {
        Assert.Equal(expected, TextureAtlasCollection.NormalizePath(input));
    }

    [Fact]
    public async Task BuildAsync_TextureTallerThanMaxHeight_Throws()
    {
        var path = WriteSolidPng("tall.png", 0xFFFFFFFF, width: 4, height: 40);
        var textureContext = Substitute.For<ITextureContext>();
        var builder = CreateBuilder(textureContext, new TextureAtlasOptions { Padding = 0, MaxAtlasWidth = 64, MaxAtlasHeight = 32 });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => builder.AddTexture(path).BuildAsync());

        Assert.Contains("tall", exception.Message);
        textureContext.DidNotReceiveWithAnyArgs().CreateTextureFromSurface(default, default, default, default);
    }

    [Fact]
    public async Task BuildAsync_TextureWiderThanMaxWidth_Throws()
    {
        var small = WriteSolidPng("small.png", 0xFFFFFFFF);
        var wide = WriteSolidPng("wide.png", 0xFFFFFFFF, width: 40, height: 4);
        var textureContext = Substitute.For<ITextureContext>();
        var builder = CreateBuilder(textureContext, new TextureAtlasOptions { Padding = 0, MaxAtlasWidth = 32, MaxAtlasHeight = 64 });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => builder.AddTexture(small).AddTexture(wide).BuildAsync());

        Assert.Contains("wide", exception.Message);
        textureContext.DidNotReceiveWithAnyArgs().CreateTextureFromSurface(default, default, default, default);
    }

    [Fact]
    public async Task BuildAsync_TexturesExceedingMaxHeightTogether_SplitAcrossAtlases()
    {
        var builder = CreateBuilder(
            Substitute.For<ITextureContext>(),
            new TextureAtlasOptions { Padding = 0, MaxAtlasWidth = 4, MaxAtlasHeight = 8 });

        for (var i = 0; i < 3; i++)
            builder.AddTexture(WriteSolidPng($"s{i}.png", 0xFFFFFFFF), $"s{i}");

        var collection = await builder.BuildAsync();

        Assert.Equal(2, collection.Atlases.Count);
        Assert.Equal(3, collection.TotalRegionCount);
    }

    [Fact]
    public async Task BuildAsync_CreatesGpuTexture_OnMainThread()
    {
        var path = WriteSolidPng("sprite.png", 0xFFFFFFFF);
        var onMainThread = false;
        bool? uploadedOnMainThread = null;

        var dispatcher = Substitute.For<IMainThreadDispatcher>();
        dispatcher
            .RunOnMainThreadAsync(Arg.Any<Action>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                onMainThread = true;
                try { call.ArgAt<Action>(0)(); }
                finally { onMainThread = false; }
                return Task.CompletedTask;
            });

        var textureContext = Substitute.For<ITextureContext>();
        textureContext
            .CreateTextureFromSurface(Arg.Any<nint>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<TextureScaleMode>())
            .Returns(_ =>
            {
                uploadedOnMainThread = onMainThread;
                return Substitute.For<ITexture>();
            });

        var builder = CreateBuilder(textureContext, new TextureAtlasOptions(), dispatcher);

        await builder.AddTexture(path).BuildAsync();

        Assert.True(uploadedOnMainThread);
    }

    private static TextureAtlasBuilder CreateBuilder(
        ITextureContext textureContext,
        TextureAtlasOptions options,
        IMainThreadDispatcher? dispatcher = null) =>
        new(
            Substitute.For<ITextureLoader>(),
            textureContext,
            dispatcher ?? CreateInlineDispatcher(),
            NullLogger<TextureAtlasBuilder>.Instance,
            NullLogger<TextureAtlas>.Instance,
            NullLogger<TextureAtlasCollection>.Instance,
            options);

    private static IMainThreadDispatcher CreateInlineDispatcher()
    {
        var dispatcher = Substitute.For<IMainThreadDispatcher>();
        dispatcher
            .RunOnMainThreadAsync(Arg.Any<Action>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<Action>(0)();
                return Task.CompletedTask;
            });
        return dispatcher;
    }

    private static ITextureContext CreateCapturingContext(AtlasCapture capture)
    {
        var textureContext = Substitute.For<ITextureContext>();
        textureContext
            .CreateTextureFromSurface(Arg.Any<nint>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<TextureScaleMode>())
            .Returns(call =>
            {
                capture.Read(call.ArgAt<nint>(0));
                return Substitute.For<ITexture>();
            });
        return textureContext;
    }

    private sealed class AtlasCapture
    {
        private uint[] _pixels = [];
        private int _width;

        public void Read(nint surface)
        {
            var info = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
            _width = info.Width;
            _pixels = new uint[info.Width * info.Height];
            for (var y = 0; y < info.Height; y++)
            for (var x = 0; x < info.Width; x++)
                _pixels[y * info.Width + x] = ReadPixel(surface, x, y);
        }

        public uint PixelAt(int x, int y) => _pixels[y * _width + x];
    }

    private string WriteSolidPng(string fileName, uint argb, int width = 4, int height = 4)
    {
        var surface = SDL3.SDL.CreateSurface(width, height, SDL3.SDL.PixelFormat.ARGB8888);
        Assert.NotEqual(nint.Zero, surface);

        try
        {
            var info = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                Marshal.WriteInt32(info.Pixels, y * info.Pitch + x * 4, unchecked((int)argb));

            var path = Path.Combine(_directory, fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Assert.True(SDL3.Image.SavePNG(surface, path));
            return path;
        }
        finally
        {
            SDL3.SDL.DestroySurface(surface);
        }
    }

    // The decoder may not round-trip colour exactly (macOS premultiplies alpha), so compare against what it produces.
    private static uint ReadDecodedPixel(string path)
    {
        var loaded = SDL3.Image.Load(path);
        Assert.NotEqual(nint.Zero, loaded);

        var converted = SDL3.SDL.ConvertSurface(loaded, SDL3.SDL.PixelFormat.ARGB8888);
        SDL3.SDL.DestroySurface(loaded);
        Assert.NotEqual(nint.Zero, converted);

        try
        {
            return ReadPixel(converted, x: 0, y: 0);
        }
        finally
        {
            SDL3.SDL.DestroySurface(converted);
        }
    }

    private static uint ReadPixel(nint surface, int x, int y)
    {
        var info = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
        return unchecked((uint)Marshal.ReadInt32(info.Pixels, y * info.Pitch + x * 4));
    }
}
