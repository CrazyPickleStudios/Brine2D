using System.Runtime.InteropServices;
using Brine2D.Rendering;
using Brine2D.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Brine2D.Tests.Rendering;

public class SDL3TextureLoaderTilesetTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "brine2d-tiles-" + Guid.NewGuid().ToString("N"));

    public SDL3TextureLoaderTilesetTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task LoadTilesetTextureAsync_PadsEachTileWithItsOwnEdgeColour()
    {
        var path = WritePng("sheet.png", 4, 2, (x, _) => x < 2 ? 0xFFFF0000u : 0xFF0000FFu);
        var capture = new SurfaceCapture();
        var loader = CreateLoader(capture);

        await loader.LoadTilesetTextureAsync(path, new TilesetSheet(2, 2, 2, 1, 0, 0), extrude: 1);

        Assert.Equal(8, capture.Width);
        Assert.Equal(4, capture.Height);
        for (var y = 0; y < capture.Height; y++)
        {
            for (var x = 0; x < 4; x++)
                Assert.Equal(0xFFFF0000u, capture.PixelAt(x, y));
            for (var x = 4; x < 8; x++)
                Assert.Equal(0xFF0000FFu, capture.PixelAt(x, y));
        }
    }

    [Fact]
    public async Task LoadTilesetTextureAsync_ZeroExtrude_LoadsImageUnchanged()
    {
        var path = WritePng("sheet.png", 4, 2, (_, _) => 0xFF00FF00u);
        var capture = new SurfaceCapture();
        var loader = CreateLoader(capture);

        await loader.LoadTilesetTextureAsync(path, new TilesetSheet(2, 2, 2, 1, 0, 0), extrude: 0);

        Assert.Equal(4, capture.Width);
        Assert.Equal(2, capture.Height);
    }

    [Fact]
    public async Task LoadTileImagesAsync_PacksImagesAndReportsTheirRegions()
    {
        var red = WritePng("red.png", 4, 4, (_, _) => 0xFFFF0000u);
        var blue = WritePng("blue.png", 2, 6, (_, _) => 0xFF0000FFu);
        var capture = new SurfaceCapture();
        var loader = CreateLoader(capture);

        var atlas = await loader.LoadTileImagesAsync([red, blue], extrude: 1);

        Assert.Equal(2, atlas.Regions.Count);
        Assert.Equal(4f, atlas.Regions[0].Width);
        Assert.Equal(4f, atlas.Regions[0].Height);
        Assert.Equal(2f, atlas.Regions[1].Width);
        Assert.Equal(6f, atlas.Regions[1].Height);
        Assert.Equal(0xFFFF0000u, capture.PixelAt((int)atlas.Regions[0].X, (int)atlas.Regions[0].Y));
        Assert.Equal(0xFF0000FFu, capture.PixelAt((int)atlas.Regions[1].X, (int)atlas.Regions[1].Y));
    }

    [Fact]
    public async Task LoadTileImagesAsync_ExtrudesEachImageIntoItsOwnBorder()
    {
        var red = WritePng("red.png", 2, 2, (_, _) => 0xFFFF0000u);
        var blue = WritePng("blue.png", 2, 2, (_, _) => 0xFF0000FFu);
        var capture = new SurfaceCapture();
        var loader = CreateLoader(capture);

        var atlas = await loader.LoadTileImagesAsync([red, blue], extrude: 1);

        foreach (var (region, colour) in new[] { (atlas.Regions[0], 0xFFFF0000u), (atlas.Regions[1], 0xFF0000FFu) })
        {
            var left = (int)region.X;
            var top = (int)region.Y;
            Assert.Equal(colour, capture.PixelAt(left - 1, top - 1));
            Assert.Equal(colour, capture.PixelAt(left + 2, top + 2));
            Assert.Equal(colour, capture.PixelAt(left - 1, top + 1));
        }
    }

    [Fact]
    public async Task LoadTileImagesAsync_MissingFile_Throws()
    {
        var loader = CreateLoader(new SurfaceCapture());

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => loader.LoadTileImagesAsync([Path.Combine(_directory, "nope.png")], extrude: 1));
    }

    [Fact]
    public async Task LoadTileImagesAsync_NoPaths_Throws()
    {
        var loader = CreateLoader(new SurfaceCapture());

        await Assert.ThrowsAsync<ArgumentException>(() => loader.LoadTileImagesAsync([], extrude: 1));
    }

    private static SDL3TextureLoader CreateLoader(SurfaceCapture capture)
    {
        var context = Substitute.For<ITextureContext>();
        context
            .CreateTextureFromSurface(Arg.Any<nint>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<TextureScaleMode>())
            .Returns(call =>
            {
                capture.Read(call.ArgAt<nint>(0));
                return Substitute.For<ITexture>();
            });

        var dispatcher = Substitute.For<IMainThreadDispatcher>();
        dispatcher
            .When(d => d.RunOnMainThread(Arg.Any<Action>(), Arg.Any<bool>()))
            .Do(call => call.ArgAt<Action>(0)());

        return new SDL3TextureLoader(NullLogger<SDL3TextureLoader>.Instance, context, dispatcher);
    }

    private string WritePng(string fileName, int width, int height, Func<int, int, uint> colour)
    {
        var surface = SDL3.SDL.CreateSurface(width, height, SDL3.SDL.PixelFormat.ARGB8888);
        Assert.NotEqual(nint.Zero, surface);

        try
        {
            var info = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                Marshal.WriteInt32(info.Pixels, y * info.Pitch + x * 4, unchecked((int)colour(x, y)));

            var path = Path.Combine(_directory, fileName);
            Assert.True(SDL3.Image.SavePNG(surface, path));
            return path;
        }
        finally
        {
            SDL3.SDL.DestroySurface(surface);
        }
    }

    private sealed class SurfaceCapture
    {
        private uint[] _pixels = [];

        public int Width { get; private set; }

        public int Height { get; private set; }

        public void Read(nint surface)
        {
            var info = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
            Width = info.Width;
            Height = info.Height;
            _pixels = new uint[Width * Height];
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                _pixels[y * Width + x] = unchecked((uint)Marshal.ReadInt32(info.Pixels, y * info.Pitch + x * 4));
        }

        public uint PixelAt(int x, int y) => _pixels[y * Width + x];
    }
}
