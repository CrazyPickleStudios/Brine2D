using Brine2D.Rendering;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Brine2D.Tests.Tilemap;

public sealed class TilesetPaddingTests
{
    private static byte[] Pixels(int width, int height, Func<int, int, byte> value)
    {
        var data = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var v = value(x, y);
                for (int c = 0; c < 4; c++)
                    data[(y * width + x) * 4 + c] = v;
            }
        }

        return data;
    }

    private static byte At(byte[] data, int width, int x, int y) => data[(y * width + x) * 4];

    [Fact]
    public void Pad_BuildsTightGridOfPaddedCells()
    {
        var sheet = new TilesetSheet(2, 2, 2, 1, 0, 0);
        var source = Pixels(4, 2, (x, _) => (byte)(x < 2 ? 10 : 20));

        var padded = TilesetPadder.Pad(source, 4, 2, sheet, 1, out var width, out var height);

        width.Should().Be(8);
        height.Should().Be(4);
        padded.Length.Should().Be(8 * 4 * 4);
    }

    [Fact]
    public void Pad_RepeatsEachTilesOwnEdgeAndNeverNeighbourColours()
    {
        var sheet = new TilesetSheet(2, 2, 2, 1, 0, 0);
        var source = Pixels(4, 2, (x, _) => (byte)(x < 2 ? 10 : 20));

        var padded = TilesetPadder.Pad(source, 4, 2, sheet, 1, out var width, out var height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < 4; x++)
                At(padded, width, x, y).Should().Be(10);
            for (int x = 4; x < 8; x++)
                At(padded, width, x, y).Should().Be(20);
        }
    }

    [Fact]
    public void Pad_CopiesTilePixelsUnchangedInsideTheCell()
    {
        var sheet = new TilesetSheet(2, 2, 1, 1, 0, 0);
        var source = Pixels(2, 2, (x, y) => (byte)(1 + x + y * 2));

        var padded = TilesetPadder.Pad(source, 2, 2, sheet, 2, out var width, out _);

        At(padded, width, 2, 2).Should().Be(1);
        At(padded, width, 3, 2).Should().Be(2);
        At(padded, width, 2, 3).Should().Be(3);
        At(padded, width, 3, 3).Should().Be(4);
    }

    [Fact]
    public void Pad_ExtrudesCornersFromTheCornerPixel()
    {
        var sheet = new TilesetSheet(2, 2, 1, 1, 0, 0);
        var source = Pixels(2, 2, (x, y) => (byte)(1 + x + y * 2));

        var padded = TilesetPadder.Pad(source, 2, 2, sheet, 2, out var width, out var height);

        At(padded, width, 0, 0).Should().Be(1);
        At(padded, width, width - 1, 0).Should().Be(2);
        At(padded, width, 0, height - 1).Should().Be(3);
        At(padded, width, width - 1, height - 1).Should().Be(4);
    }

    [Fact]
    public void Pad_HonoursMarginAndSpacingInTheSource()
    {
        var sheet = new TilesetSheet(2, 1, 2, 1, 1, 3);
        var source = Pixels(8, 3, (x, _) => (byte)(x));
        // Margin 1: tile 0 covers x 1-2, tile 1 starts at 1 + 2 + 3 = 6.

        var padded = TilesetPadder.Pad(source, 8, 3, sheet, 1, out var width, out _);

        At(padded, width, 1, 1).Should().Be(1);
        At(padded, width, 2, 1).Should().Be(2);
        At(padded, width, 4 + 1, 1).Should().Be(6);
        At(padded, width, 4 + 2, 1).Should().Be(7);
    }

    [Fact]
    public void Pad_TilesOutsideTheSourceStayTransparent()
    {
        var sheet = new TilesetSheet(2, 2, 2, 1, 0, 0);
        var source = Pixels(2, 2, (_, _) => 9);

        var padded = TilesetPadder.Pad(source, 2, 2, sheet, 1, out var width, out _);

        At(padded, width, 1, 1).Should().Be(9);
        At(padded, width, 5, 1).Should().Be(0);
    }

    [Fact]
    public void Pad_InvalidArguments_Throw()
    {
        var sheet = new TilesetSheet(2, 2, 1, 1, 0, 0);
        var source = Pixels(2, 2, (_, _) => 1);

        var negative = () => TilesetPadder.Pad(source, 2, 2, sheet, -1, out _, out _);
        var emptySheet = () => TilesetPadder.Pad(source, 2, 2, sheet with { Columns = 0 }, 1, out _, out _);
        var shortBuffer = () => TilesetPadder.Pad(new byte[4], 2, 2, sheet, 1, out _, out _);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        emptySheet.Should().Throw<ArgumentException>();
        shortBuffer.Should().Throw<ArgumentException>();
    }

    private static Brine2D.Tilemap.Tilemap MapWithTileset()
    {
        var map = new Brine2D.Tilemap.Tilemap(16, 16, 4, 4);
        map.AddTileset(new Brine2D.Tilemap.Tileset
        {
            Name = "terrain",
            ImagePath = "terrain.png",
            TileWidth = 16,
            TileHeight = 16,
            Columns = 4,
            Rows = 2,
            Margin = 1,
            Spacing = 2
        });
        return map;
    }

    [Fact]
    public async Task LoadTilesetAsync_WithPaddingLoader_RequestsPaddedTexture()
    {
        var loader = Substitute.For<ITextureLoader, ITilesetTextureLoader>();
        var padding = (ITilesetTextureLoader)loader;
        padding.LoadTilesetTextureAsync(default!, default, default, default, default)
            .ReturnsForAnyArgs(Task.FromResult(Substitute.For<ITexture>()));

        using var renderer = new TilemapRenderer();
        await renderer.LoadTilesetAsync(MapWithTileset(), loader);

        await padding.Received(1).LoadTilesetTextureAsync(
            "terrain.png",
            new TilesetSheet(16, 16, 4, 2, 1, 2),
            1,
            TextureScaleMode.Nearest,
            Arg.Any<CancellationToken>());
        await loader.DidNotReceiveWithAnyArgs().LoadTextureAsync(default!, default, default);
    }

    [Fact]
    public async Task LoadTilesetAsync_ZeroExtrude_UsesPlainTextureLoading()
    {
        var loader = Substitute.For<ITextureLoader, ITilesetTextureLoader>();
        loader.LoadTextureAsync(default!, default, default)
            .ReturnsForAnyArgs(Task.FromResult(Substitute.For<ITexture>()));

        using var renderer = new TilemapRenderer { TilesetExtrude = 0 };
        await renderer.LoadTilesetAsync(MapWithTileset(), loader);

        await loader.Received(1).LoadTextureAsync("terrain.png", TextureScaleMode.Nearest, Arg.Any<CancellationToken>());
        await ((ITilesetTextureLoader)loader).DidNotReceiveWithAnyArgs()
            .LoadTilesetTextureAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task LoadTilesetAsync_LoaderWithoutPaddingSupport_FallsBackToPlainTexture()
    {
        var loader = Substitute.For<ITextureLoader>();
        loader.LoadTextureAsync(default!, default, default)
            .ReturnsForAnyArgs(Task.FromResult(Substitute.For<ITexture>()));

        using var renderer = new TilemapRenderer();
        await renderer.LoadTilesetAsync(MapWithTileset(), loader);

        await loader.Received(1).LoadTextureAsync("terrain.png", TextureScaleMode.Nearest, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void TilesetExtrude_DefaultsToOne()
    {
        new TilemapRenderer().TilesetExtrude.Should().Be(1);
    }

    [Fact]
    public void Packer_PlacesImagesWithoutOverlapIncludingPadding()
    {
        var sizes = new[] { (16, 16), (16, 32), (8, 8), (32, 16), (16, 16) };

        var positions = TileImagePacker.Pack(sizes, 1, 64, out var width, out var height);

        for (int i = 0; i < sizes.Length; i++)
        {
            positions[i].X.Should().BeGreaterThanOrEqualTo(1);
            positions[i].Y.Should().BeGreaterThanOrEqualTo(1);
            (positions[i].X + sizes[i].Item1 + 1).Should().BeLessThanOrEqualTo(width);
            (positions[i].Y + sizes[i].Item2 + 1).Should().BeLessThanOrEqualTo(height);

            for (int j = i + 1; j < sizes.Length; j++)
            {
                var overlaps =
                    positions[i].X - 1 < positions[j].X + sizes[j].Item1 + 1 &&
                    positions[j].X - 1 < positions[i].X + sizes[i].Item1 + 1 &&
                    positions[i].Y - 1 < positions[j].Y + sizes[j].Item2 + 1 &&
                    positions[j].Y - 1 < positions[i].Y + sizes[i].Item2 + 1;
                overlaps.Should().BeFalse($"cells {i} and {j} must not overlap");
            }
        }
    }

    [Fact]
    public void Packer_WrapsToNewRowAtMaxWidth()
    {
        var sizes = new[] { (30, 10), (30, 10), (30, 10) };

        TileImagePacker.Pack(sizes, 0, 64, out var width, out var height);

        width.Should().Be(60);
        height.Should().Be(20);
    }

    [Fact]
    public void Packer_ImageWiderThanMaxWidth_StillFits()
    {
        TileImagePacker.Pack(new[] { (100, 10) }, 2, 64, out var width, out var height);

        width.Should().Be(104);
        height.Should().Be(14);
    }

    [Fact]
    public void Packer_ReturnsPositionsInInputOrder()
    {
        var positions = TileImagePacker.Pack(new[] { (10, 5), (10, 20) }, 0, 100, out _, out _);

        // The taller image is placed first, so it takes the origin.
        positions[1].Should().Be((0, 0));
        positions[0].Should().Be((10, 0));
    }

    [Fact]
    public void Packer_NegativePaddingOrZeroWidth_Throws()
    {
        var negative = () => TileImagePacker.Pack(new[] { (1, 1) }, -1, 64, out _, out _);
        var zeroWidth = () => TileImagePacker.Pack(new[] { (1, 1) }, 0, 0, out _, out _);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        zeroWidth.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static Brine2D.Tilemap.Tilemap MapWithCollectionTileset()
    {
        var map = new Brine2D.Tilemap.Tilemap(16, 16, 4, 4);
        var tileset = new Brine2D.Tilemap.Tileset { Name = "props", TileWidth = 16, TileHeight = 32, FirstGid = 1 };
        tileset.TileImages[1] = new Brine2D.Tilemap.TileImage("rock.png", 16, 16);
        tileset.TileImages[2] = new Brine2D.Tilemap.TileImage("tree.png", 16, 32);
        tileset.TileImages[3] = new Brine2D.Tilemap.TileImage("rock.png", 16, 16);
        map.AddTileset(tileset);
        return map;
    }

    [Fact]
    public async Task LoadTilesetAsync_ImageCollection_PacksDistinctImagesIntoOneAtlas()
    {
        var loader = Substitute.For<ITextureLoader, ITilesetTextureLoader>();
        var padding = (ITilesetTextureLoader)loader;
        var atlasTexture = Substitute.For<ITexture>();
        padding.LoadTileImagesAsync(default!, default, default, default)
            .ReturnsForAnyArgs(Task.FromResult(new TileImageAtlas(
                atlasTexture,
                [new Brine2D.Core.Rectangle(1, 1, 16, 16), new Brine2D.Core.Rectangle(20, 1, 16, 32)])));

        using var renderer = new TilemapRenderer();
        await renderer.LoadTilesetAsync(MapWithCollectionTileset(), loader);

        await padding.Received(1).LoadTileImagesAsync(
            Arg.Is<IReadOnlyList<string>>(p => p.SequenceEqual(new[] { "rock.png", "tree.png" })),
            1,
            TextureScaleMode.Nearest,
            Arg.Any<CancellationToken>());
        await loader.DidNotReceiveWithAnyArgs().LoadTextureAsync(default!, default, default);
    }

    [Fact]
    public async Task LoadTilesetAsync_ImageCollection_SameMapLoadedTwice_DoesNotRepackLoadedImages()
    {
        var loader = Substitute.For<ITextureLoader, ITilesetTextureLoader>();
        var padding = (ITilesetTextureLoader)loader;
        padding.LoadTileImagesAsync(default!, default, default, default)
            .ReturnsForAnyArgs(Task.FromResult(new TileImageAtlas(
                Substitute.For<ITexture>(),
                [new Brine2D.Core.Rectangle(1, 1, 16, 16), new Brine2D.Core.Rectangle(20, 1, 16, 32)])));

        using var renderer = new TilemapRenderer();
        var map = MapWithCollectionTileset();
        await renderer.LoadTilesetAsync(map, loader);
        await renderer.LoadTilesetAsync(map, loader);

        await padding.ReceivedWithAnyArgs(1).LoadTileImagesAsync(default!, default, default, default);
    }

    [Fact]
    public async Task LoadTilesetAsync_ImageCollection_LoaderWithoutPacking_LoadsEachImageSeparately()
    {
        var loader = Substitute.For<ITextureLoader>();
        loader.LoadTextureAsync(default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromResult(Substitute.For<ITexture>()));

        using var renderer = new TilemapRenderer();
        await renderer.LoadTilesetAsync(MapWithCollectionTileset(), loader);

        await loader.Received(1).LoadTextureAsync("rock.png", TextureScaleMode.Nearest, Arg.Any<CancellationToken>());
        await loader.Received(1).LoadTextureAsync("tree.png", TextureScaleMode.Nearest, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnloadAll_ImageCollection_UnloadsEachAtlasTextureOnce()
    {
        var loader = Substitute.For<ITextureLoader, ITilesetTextureLoader>();
        var padding = (ITilesetTextureLoader)loader;
        var atlasTexture = Substitute.For<ITexture>();
        padding.LoadTileImagesAsync(default!, default, default, default)
            .ReturnsForAnyArgs(Task.FromResult(new TileImageAtlas(
                atlasTexture,
                [new Brine2D.Core.Rectangle(1, 1, 16, 16), new Brine2D.Core.Rectangle(20, 1, 16, 32)])));

        using var renderer = new TilemapRenderer();
        await renderer.LoadTilesetAsync(MapWithCollectionTileset(), loader);
        renderer.UnloadAll(loader);

        loader.Received(1).UnloadTexture(atlasTexture);
    }
}
