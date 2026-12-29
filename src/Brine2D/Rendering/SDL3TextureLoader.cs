using Brine2D.Assets;
using Brine2D.Rendering;
using Brine2D.Threading;
using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;

namespace Brine2D.Rendering;

public class SDL3TextureLoader : ITextureLoader, ITilesetTextureLoader
{
    private readonly ILogger<SDL3TextureLoader> _logger;
    private readonly ITextureContext _textureContext;
    private readonly IMainThreadDispatcher _mainThreadDispatcher;
    private readonly AssetOptions? _assetOptions;
    private readonly List<ITexture> _loadedTextures = new();
    private readonly Lock _texturesLock = new();
    private int _disposed;

    public SDL3TextureLoader(
        ILogger<SDL3TextureLoader> logger,
        ITextureContext textureContext,
        IMainThreadDispatcher mainThreadDispatcher,
        AssetOptions? assetOptions = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _textureContext = textureContext ?? throw new ArgumentNullException(nameof(textureContext));
        _mainThreadDispatcher = mainThreadDispatcher ?? throw new ArgumentNullException(nameof(mainThreadDispatcher));
        _assetOptions = assetOptions;
    }

    public async Task<ITexture> LoadTextureAsync(
        string path,
        TextureScaleMode scaleMode = TextureScaleMode.Linear,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed == 1, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetPaths.Resolve(path, _assetOptions);

        if (!File.Exists(path))
            throw new FileNotFoundException($"Texture file not found: {path}");

        var fileData = await Task.Run(
            () => File.ReadAllBytes(path), 
            cancellationToken);

        var surfaceInfo = await Task.Run(
            () => DecodeImageData(fileData, path),
            cancellationToken);

        bool surfaceConsumed = false;
        try
        {
            ITexture texture = null!;
            _mainThreadDispatcher.RunOnMainThread(() =>
            {
                surfaceConsumed = true;
                texture = CreateTextureFromSurface(surfaceInfo, scaleMode, path);
            }, waitForCompletion: true);

            return texture;
        }
        catch
        {
            if (!surfaceConsumed)
                SDL3.SDL.DestroySurface(surfaceInfo.Surface);
            throw;
        }
    }

    public async Task<ITexture> LoadTilesetTextureAsync(
        string path,
        TilesetSheet sheet,
        int extrude,
        TextureScaleMode scaleMode = TextureScaleMode.Nearest,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed == 1, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetPaths.Resolve(path, _assetOptions);

        if (extrude <= 0)
            return await LoadTextureAsync(path, scaleMode, cancellationToken);

        if (!File.Exists(path))
            throw new FileNotFoundException($"Texture file not found: {path}");

        var fileData = await Task.Run(() => File.ReadAllBytes(path), cancellationToken);

        var padded = await Task.Run(
            () => BuildPaddedTilesetSurface(fileData, path, sheet, extrude),
            cancellationToken);

        bool surfaceConsumed = false;
        try
        {
            ITexture texture = null!;
            _mainThreadDispatcher.RunOnMainThread(() =>
            {
                surfaceConsumed = true;
                texture = CreateTextureFromSurface(padded, scaleMode, path);
            }, waitForCompletion: true);

            return texture;
        }
        catch
        {
            if (!surfaceConsumed)
                SDL3.SDL.DestroySurface(padded.Surface);
            throw;
        }
    }

    public ITexture LoadTexture(string path, TextureScaleMode scaleMode = TextureScaleMode.Linear)
    {
        ObjectDisposedException.ThrowIf(_disposed == 1, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetPaths.Resolve(path, _assetOptions);

        if (!File.Exists(path))
            throw new FileNotFoundException($"Texture file not found: {path}");

        var surface = SDL3.Image.Load(path);
        if (surface == IntPtr.Zero)
        {
            var error = SDL3.SDL.GetError();
            _logger.LogError("Failed to load image {Path}: {Error}", path, error);
            throw new InvalidOperationException($"Failed to load image: {error}");
        }

        try
        {
            var surfaceStruct = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
            var width = surfaceStruct.Width;
            var height = surfaceStruct.Height;

            if (width <= 0 || height <= 0)
            {
                _logger.LogError("Invalid surface dimensions for {Path}: {Width}x{Height}", path, width, height);
                throw new InvalidOperationException($"Invalid surface dimensions: {width}x{height}");
            }

            ITexture texture = null!;
            _mainThreadDispatcher.RunOnMainThread(() =>
            {
                texture = _textureContext.CreateTextureFromSurface(surface, width, height, scaleMode);

                lock (_texturesLock)
                {
                    _loadedTextures.Add(texture);
                }
            }, waitForCompletion: true);

            _logger.LogDebug("Texture loaded: {Path} ({Width}x{Height})", path, width, height);

            return texture;
        }
        finally
        {
            SDL3.SDL.DestroySurface(surface);
        }
    }

    public ITexture CreateTexture(int width, int height, TextureScaleMode scaleMode = TextureScaleMode.Linear)
    {
        ObjectDisposedException.ThrowIf(_disposed == 1, this);

        if (width <= 0 || height <= 0)
            throw new ArgumentException("Width and height must be positive");

        ITexture texture = null!;
        
        _mainThreadDispatcher.RunOnMainThread(() =>
        {
            texture = _textureContext.CreateBlankTexture(width, height, scaleMode);
            lock (_texturesLock)
            {
                _loadedTextures.Add(texture);
            }
        }, waitForCompletion: true);
        
        return texture;
    }

    public void UnloadTexture(ITexture texture)
    {
        if (texture == null) return;

        _textureContext.ReleaseTexture(texture);
        lock (_texturesLock)
        {
            _loadedTextures.Remove(texture);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;

        List<ITexture> textures;
        lock (_texturesLock)
        {
            textures = [.._loadedTextures];
            _loadedTextures.Clear();
        }

        _logger.LogInformation("Disposing texture loader and {Count} textures", textures.Count);

        foreach (var texture in textures)
        {
            _textureContext.ReleaseTexture(texture);
        }
    }

    private ITexture CreateTextureFromSurface(SurfaceInfo surfaceInfo, TextureScaleMode scaleMode, string path)
    {
        try
        {
            var texture = _textureContext.CreateTextureFromSurface(
                surfaceInfo.Surface,
                surfaceInfo.Width,
                surfaceInfo.Height,
                scaleMode);
            
            lock (_texturesLock)
            {
                _loadedTextures.Add(texture);
            }

            _logger.LogDebug("Texture created: {Path} ({Width}x{Height})", 
                path, texture.Width, texture.Height);
            
            return texture;
        }
        finally
        {
            SDL3.SDL.DestroySurface(surfaceInfo.Surface);
        }
    }

    private SurfaceInfo BuildPaddedTilesetSurface(byte[] fileData, string path, TilesetSheet sheet, int extrude)
    {
        var (sourcePixels, sourceWidth, sourceHeight) = DecodePixels(fileData, path);

        if (sheet.Rows <= 0)
        {
            int usable = sourceHeight - sheet.Margin + sheet.Spacing;
            sheet = sheet with { Rows = Math.Max(1, usable / (sheet.TileHeight + sheet.Spacing)) };
        }

        var padded = TilesetPadder.Pad(sourcePixels, sourceWidth, sourceHeight, sheet, extrude, out var width, out var height);
        return CreateSurfaceFromPixels(padded, width, height);
    }

    public async Task<TileImageAtlas> LoadTileImagesAsync(
        IReadOnlyList<string> paths,
        int extrude,
        TextureScaleMode scaleMode = TextureScaleMode.Nearest,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed == 1, this);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentOutOfRangeException.ThrowIfNegative(extrude);

        if (paths.Count == 0)
            throw new ArgumentException("At least one image path is required.", nameof(paths));

        paths = [.. paths.Select(p => AssetPaths.Resolve(p, _assetOptions))];

        foreach (var path in paths)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Texture file not found: {path}");
        }

        var packed = await Task.Run(() => BuildTileImageAtlasSurface(paths, extrude, cancellationToken), cancellationToken);

        bool surfaceConsumed = false;
        try
        {
            ITexture texture = null!;
            _mainThreadDispatcher.RunOnMainThread(() =>
            {
                surfaceConsumed = true;
                texture = CreateTextureFromSurface(packed.Surface, scaleMode, "tile image atlas");
            }, waitForCompletion: true);

            return new TileImageAtlas(texture, packed.Regions);
        }
        catch
        {
            if (!surfaceConsumed)
                SDL3.SDL.DestroySurface(packed.Surface.Surface);
            throw;
        }
    }

    private (SurfaceInfo Surface, Core.Rectangle[] Regions) BuildTileImageAtlasSurface(
        IReadOnlyList<string> paths,
        int extrude,
        CancellationToken cancellationToken)
    {
        var images = new (byte[] Pixels, int Width, int Height)[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            images[i] = DecodePixels(File.ReadAllBytes(paths[i]), paths[i]);
        }

        var positions = TileImagePacker.Pack(
            images.Select(i => (i.Width, i.Height)).ToArray(),
            extrude,
            TileImagePacker.DefaultMaxWidth,
            out var atlasWidth,
            out var atlasHeight);

        var atlas = new byte[atlasWidth * atlasHeight * 4];
        var regions = new Core.Rectangle[paths.Count];

        for (int i = 0; i < images.Length; i++)
        {
            var (pixels, width, height) = images[i];
            var (left, top) = positions[i];
            regions[i] = new Core.Rectangle(left, top, width, height);

            for (int y = -extrude; y < height + extrude; y++)
            {
                int sy = Math.Clamp(y, 0, height - 1);
                for (int x = -extrude; x < width + extrude; x++)
                {
                    int sx = Math.Clamp(x, 0, width - 1);
                    pixels.AsSpan((sy * width + sx) * 4, 4)
                        .CopyTo(atlas.AsSpan(((top + y) * atlasWidth + left + x) * 4, 4));
                }
            }
        }

        return (CreateSurfaceFromPixels(atlas, atlasWidth, atlasHeight), regions);
    }

    private static unsafe (byte[] Pixels, int Width, int Height) DecodePixelsFromSurface(nint surface)
    {
        var s = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
        var pixels = new byte[s.Width * s.Height * 4];
        var source = (byte*)s.Pixels;

        for (int y = 0; y < s.Height; y++)
        {
            new ReadOnlySpan<byte>(source + y * s.Pitch, s.Width * 4)
                .CopyTo(pixels.AsSpan(y * s.Width * 4, s.Width * 4));
        }

        return (pixels, s.Width, s.Height);
    }

    private (byte[] Pixels, int Width, int Height) DecodePixels(byte[] fileData, string path)
    {
        var decoded = DecodeImageData(fileData, path);
        var converted = SDL3.SDL.ConvertSurface(decoded.Surface, SDL3.SDL.PixelFormat.ARGB8888);
        SDL3.SDL.DestroySurface(decoded.Surface);

        if (converted == IntPtr.Zero)
            throw new InvalidOperationException($"Failed to convert image {path}: {SDL3.SDL.GetError()}");

        try
        {
            return DecodePixelsFromSurface(converted);
        }
        finally
        {
            SDL3.SDL.DestroySurface(converted);
        }
    }

    private static unsafe SurfaceInfo CreateSurfaceFromPixels(byte[] pixels, int width, int height)
    {
        var surface = SDL3.SDL.CreateSurface(width, height, SDL3.SDL.PixelFormat.ARGB8888);
        if (surface == IntPtr.Zero)
            throw new InvalidOperationException($"Failed to create surface: {SDL3.SDL.GetError()}");

        var d = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
        var dest = (byte*)d.Pixels;
        for (int y = 0; y < height; y++)
        {
            pixels.AsSpan(y * width * 4, width * 4)
                .CopyTo(new Span<byte>(dest + y * d.Pitch, width * 4));
        }

        return new SurfaceInfo { Surface = surface, Width = width, Height = height };
    }

    private SurfaceInfo DecodeImageData(byte[] fileData, string path)
    {
        var handle = GCHandle.Alloc(fileData, GCHandleType.Pinned);
        
        try
        {
            var dataPtr = handle.AddrOfPinnedObject();
            var rwOps = SDL3.SDL.IOFromConstMem(dataPtr, (nuint)fileData.Length);
            
            if (rwOps == IntPtr.Zero)
                throw new InvalidOperationException($"Failed to create IO: {SDL3.SDL.GetError()}");

            var surface = SDL3.Image.LoadIO(rwOps, true);
            
            if (surface == IntPtr.Zero)
                throw new InvalidOperationException($"Failed to decode {path}: {SDL3.SDL.GetError()}");

            var surfaceStruct = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
            
            return new SurfaceInfo
            {
                Surface = surface,
                Width = surfaceStruct.Width,
                Height = surfaceStruct.Height
            };
        }
        finally
        {
            handle.Free();
        }
    }

    private struct SurfaceInfo
    {
        public IntPtr Surface;
        public int Width;
        public int Height;
    }
}