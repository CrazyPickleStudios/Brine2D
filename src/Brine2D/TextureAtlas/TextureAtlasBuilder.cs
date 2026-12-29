using Brine2D.Animation;
using Brine2D.Assets;
using Brine2D.Rendering;
using Brine2D.Rendering.TextureAtlas;
using Brine2D.Threading;
using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;
using Brine2D.Core;

namespace Brine2D.Rendering.SDL.TextureAtlas;

/// <summary>
/// Builds texture atlases by packing multiple textures into a single larger texture.
/// Uses a simple shelf-packing algorithm optimized for sprite-based games.
/// </summary>
public sealed class TextureAtlasBuilder : ITextureAtlasBuilder
{
    private readonly ITextureLoader _textureLoader;
    private readonly ITextureContext _textureContext;
    private readonly IMainThreadDispatcher _mainThreadDispatcher;
    private readonly ILogger<TextureAtlasBuilder> _logger;
    private readonly ILogger<TextureAtlas> _atlasLogger;
    private readonly ILogger<TextureAtlasCollection> _collectionLogger;
    private readonly TextureAtlasOptions _options;
    private readonly AssetOptions? _assetOptions;

    private readonly List<TextureEntry> _textures = new();
    private string _atlasName = "Atlas";
    private int _maxWidth = 2048;
    private int _maxHeight = 2048;
    private int _padding = 2;
    private bool _usePowerOfTwo = true;
    private TextureScaleMode _scaleMode = TextureScaleMode.Nearest;
    private int _extrude = 0;

    // Headless mode has no GPU and may have no SDL: pack from the file headers and make a size-only texture.
    private bool IsHeadless => _textureContext is HeadlessTextureContext;

    public TextureAtlasBuilder(
        ITextureLoader textureLoader,
        ITextureContext textureContext,
        IMainThreadDispatcher mainThreadDispatcher,
        ILogger<TextureAtlasBuilder> logger,
        ILogger<TextureAtlas> atlasLogger,
        ILogger<TextureAtlasCollection> collectionLogger,
        TextureAtlasOptions options,
        AssetOptions? assetOptions = null)
    {
        _textureLoader = textureLoader ?? throw new ArgumentNullException(nameof(textureLoader));
        _textureContext = textureContext ?? throw new ArgumentNullException(nameof(textureContext));
        _mainThreadDispatcher = mainThreadDispatcher ?? throw new ArgumentNullException(nameof(mainThreadDispatcher));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _atlasLogger = atlasLogger ?? throw new ArgumentNullException(nameof(atlasLogger));
        _collectionLogger = collectionLogger ?? throw new ArgumentNullException(nameof(collectionLogger));
        _options = options ?? new TextureAtlasOptions();
        _assetOptions = assetOptions;

        // Apply defaults from options
        _maxWidth = _options.MaxAtlasWidth;
        _maxHeight = _options.MaxAtlasHeight;
        _padding = _options.Padding;
        _usePowerOfTwo = _options.UsePowerOfTwo;
        _scaleMode = _options.DefaultScaleMode;
        _extrude = _options.Extrude;
    }

    public ITextureAtlasBuilder WithName(string name)
    {
        _atlasName = name ?? throw new ArgumentNullException(nameof(name));
        return this;
    }

    public ITextureAtlasBuilder AddTexture(string path, string? name = null)
    {
        var entryName = name ?? Path.GetFileNameWithoutExtension(path);
        _textures.Add(new TextureEntry(path, entryName));
        return this;
    }

    public ITextureAtlasBuilder AddFolder(string folderPath, string pattern = "*.png", bool recursive = false)
    {
        var resolvedFolder = AssetPaths.Resolve(folderPath, _assetOptions);
        if (!Directory.Exists(resolvedFolder))
        {
            _logger.LogWarning("Folder '{FolderPath}' does not exist", folderPath);
            return this;
        }

        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var files = Directory.GetFiles(resolvedFolder, pattern, searchOption);

        foreach (var file in files)
        {
            // Keep the path as the caller spelled it so path aliases keep matching.
            var entryPath = Path.Combine(folderPath, Path.GetRelativePath(resolvedFolder, file));
            _textures.Add(new TextureEntry(entryPath, GetFolderRegionName(folderPath, entryPath)));
        }

        _logger.LogInformation("Added {Count} textures from folder '{FolderPath}'", files.Length, folderPath);
        return this;
    }

    /// <summary>
    /// Region name for a file added through <see cref="AddFolder"/>: its path relative to the folder, without
    /// extension, using '/' separators (for example <c>enemies/slime</c>). Files in the folder root keep their bare name.
    /// </summary>
    internal static string GetFolderRegionName(string folderPath, string filePath)
    {
        var relative = Path.GetRelativePath(folderPath, filePath);
        return Path.ChangeExtension(relative, null).Replace('\\', '/');
    }

    public ITextureAtlasBuilder WithMaxSize(int maxWidth, int maxHeight)
    {
        _maxWidth = maxWidth;
        _maxHeight = maxHeight;
        return this;
    }

    public ITextureAtlasBuilder WithPadding(int padding)
    {
        _padding = Math.Max(0, padding);
        return this;
    }

    public ITextureAtlasBuilder WithPowerOfTwo(bool usePowerOfTwo = true)
    {
        _usePowerOfTwo = usePowerOfTwo;
        return this;
    }

    public ITextureAtlasBuilder WithScaleMode(TextureScaleMode scaleMode)
    {
        _scaleMode = scaleMode;
        return this;
    }

    public ITextureAtlasBuilder WithExtrude(int pixels)
    {
        _extrude = Math.Max(0, pixels);
        return this;
    }

    public async Task<ITextureAtlasCollection> BuildAsync(CancellationToken cancellationToken = default)
    {
        if (_textures.Count == 0)
        {
            throw new InvalidOperationException("Cannot build atlas: no textures added");
        }

        ValidateUniqueNames();

        _logger.LogInformation("Building texture atlas collection '{AtlasName}' with {Count} textures", 
            _atlasName, _textures.Count);

        // Load all textures
        var loadedTextures = new List<LoadedTexture>();
        
        try
        {
            foreach (var entry in _textures)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var surface = IsHeadless ? nint.Zero : await LoadTextureToSurfaceAsync(entry.Path, cancellationToken);
                if (surface != nint.Zero)
                {
                    var surfaceStruct = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
                    loadedTextures.Add(new LoadedTexture(
                        entry.Name,
                        surface,
                        surfaceStruct.Width,
                        surfaceStruct.Height));
                }
                else if (IsHeadless && TryGetHeadlessSize(entry.Path, out var width, out var height))
                {
                    loadedTextures.Add(new LoadedTexture(entry.Name, nint.Zero, width, height));
                }
                else
                {
                    _logger.LogWarning("Failed to load texture '{Path}' for atlas", entry.Path);
                }
            }

            if (loadedTextures.Count == 0)
            {
                throw new InvalidOperationException("No textures were loaded successfully");
            }

            ValidateTextureSizes(loadedTextures);

            // Create collection
            var collection = new TextureAtlasCollection(_atlasName, _collectionLogger);

            // Pack textures into multiple atlases as needed
            var remainingTextures = loadedTextures.OrderByDescending(t => t.Height).ThenByDescending(t => t.Width).ToList();
            int atlasIndex = 0;

            while (remainingTextures.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var atlasName = loadedTextures.Count > _maxWidth * _maxHeight / 1024 
                    ? $"{_atlasName}_{atlasIndex}" 
                    : _atlasName;

                var (atlas, packedCount) = await BuildSingleAtlasAsync(
                    atlasName,
                    remainingTextures,
                    cancellationToken);

                collection.AddAtlas(atlas);
                remainingTextures = remainingTextures.Skip(packedCount).ToList();
                atlasIndex++;

                _logger.LogInformation(
                    "Built atlas {Index}: '{AtlasName}' with {RegionCount} regions. Remaining: {Remaining}",
                    atlasIndex, atlasName, atlas.RegionCount, remainingTextures.Count);
            }

            foreach (var entry in _textures)
                collection.AddPathAlias(entry.Path, entry.Name);

            _logger.LogInformation(
                "Successfully built atlas collection '{CollectionName}': {AtlasCount} atlases, {TotalRegions} total regions",
                _atlasName, collection.Atlases.Count, collection.TotalRegionCount);

            return collection;
        }
        finally
        {
            // Clean up loaded surfaces
            foreach (var loaded in loadedTextures)
            {
                if (loaded.Surface != nint.Zero)
                {
                    SDL3.SDL.DestroySurface(loaded.Surface);
                }
            }
        }
    }

    private async Task<(ITextureAtlas atlas, int packedCount)> BuildSingleAtlasAsync(
        string atlasName,
        List<LoadedTexture> textures,
        CancellationToken cancellationToken)
    {
        // Pack as many textures as will fit
        var packedRegions = new List<PackedRegion>();
        int currentX = _padding;
        int currentY = _padding;
        int rowHeight = 0;
        int maxWidth = 0;
        int maxHeight = 0;
        int packedCount = 0;

        foreach (var texture in textures)
        {
            int width = texture.Width + _padding * 2;
            int height = texture.Height + _padding * 2;

            // Move to the next row when this texture doesn't fit on the current one
            if (currentX + width > _maxWidth)
            {
                currentX = _padding;
                currentY += rowHeight;
                rowHeight = 0;
            }

            // This texture and the remaining ones go to the next atlas
            if (currentX + width > _maxWidth || currentY + height > _maxHeight)
            {
                break;
            }

            // Place texture
            packedRegions.Add(new PackedRegion(
                texture,
                currentX,
                currentY));

            // Update position
            currentX += width;
            rowHeight = Math.Max(rowHeight, height);
            maxWidth = Math.Max(maxWidth, currentX);
            maxHeight = Math.Max(maxHeight, currentY + height);
            packedCount++;
        }

        if (packedRegions.Count == 0)
        {
            throw new InvalidOperationException(
                $"Single texture too large for atlas (max size: {_maxWidth}x{_maxHeight})");
        }

        // Apply power-of-two if requested
        int atlasWidth = _usePowerOfTwo ? NextPowerOfTwo(maxWidth) : maxWidth;
        int atlasHeight = _usePowerOfTwo ? NextPowerOfTwo(maxHeight) : maxHeight;

        ITexture atlasTexture = IsHeadless
            ? _textureContext.CreateBlankTexture(atlasWidth, atlasHeight, _scaleMode)
            : await ComposeAtlasTextureAsync(packedRegions, atlasWidth, atlasHeight);

        var atlas = new TextureAtlas(atlasName, atlasTexture, _atlasLogger);

        foreach (var region in packedRegions)
        {
            var rect = new Rectangle(region.X, region.Y, region.Width, region.Height);
            var atlasRegion = new AtlasRegion(region.Name, rect, atlasTexture, region.Width, region.Height);
            atlas.AddRegion(atlasRegion);
        }

        return (atlas, packedCount);
    }

    private bool TryGetHeadlessSize(string path, out int width, out int height)
    {
        var resolved = AssetPaths.Resolve(path, _assetOptions);

        if (ImageHeaderReader.TryReadSize(resolved, out width, out height))
            return true;

        // An existing file in a format the header reader does not know still gets a region, as with the headless loader.
        width = height = HeadlessTextureLoader.FallbackSize;
        return File.Exists(resolved);
    }

    private async Task<ITexture> ComposeAtlasTextureAsync(List<PackedRegion> packedRegions, int atlasWidth, int atlasHeight)
    {
        var atlasSurface = SDL3.SDL.CreateSurface(atlasWidth, atlasHeight, SDL3.SDL.PixelFormat.ARGB8888);
        if (atlasSurface == nint.Zero)
        {
            throw new InvalidOperationException($"Failed to create atlas surface: {SDL3.SDL.GetError()}");
        }

        try
        {
            // Clear to transparent
            SDL3.SDL.ClearSurface(atlasSurface, 0, 0, 0, 0);

            // Blit textures
            foreach (var region in packedRegions)
            {
                var loaded = region.Source;

                var srcRect = new SDL3.SDL.Rect { X = 0, Y = 0, W = loaded.Width, H = loaded.Height };
                var dstRect = new SDL3.SDL.Rect { X = region.X, Y = region.Y, W = region.Width, H = region.Height };

                // Copy pixels verbatim. The default blend mode multiplies color by alpha onto the
                // transparent canvas, which darkens soft edges once the atlas is alpha-blended again.
                if (!SDL3.SDL.SetSurfaceBlendMode(loaded.Surface, SDL3.SDL.BlendMode.None))
                {
                    _logger.LogWarning("Failed to disable blending for texture '{Name}': {Error}", region.Name, SDL3.SDL.GetError());
                }

                if (!SDL3.SDL.BlitSurface(loaded.Surface, ref srcRect, atlasSurface, ref dstRect))
                {
                    _logger.LogWarning("Failed to blit texture '{Name}' to atlas", region.Name);
                }

                if (_extrude > 0)
                    ExtrudeRegion(atlasSurface, region.X, region.Y, region.Width, region.Height, _extrude);
            }

            // Create GPU texture on the main thread, like SDL3TextureLoader. The surface is destroyed
            // in the finally block below, so the upload must finish before this method returns.
            ITexture atlasTexture = null!;
            await _mainThreadDispatcher.RunOnMainThreadAsync(
                () => atlasTexture = _textureContext.CreateTextureFromSurface(atlasSurface, atlasWidth, atlasHeight, _scaleMode),
                CancellationToken.None);

            return atlasTexture;
        }
        finally
        {
            SDL3.SDL.DestroySurface(atlasSurface);
        }
    }

    public ITextureAtlasBuilder Clear()
    {
        _textures.Clear();
        return this;
    }

    private void ValidateUniqueNames()
    {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in _textures)
        {
            if (!seen.TryAdd(entry.Name, entry.Path))
            {
                throw new InvalidOperationException(
                    $"Cannot build atlas: the name '{entry.Name}' is used by both '{seen[entry.Name]}' and '{entry.Path}'. " +
                    "Pass a unique name to AddTexture so each region can be looked up.");
            }
        }
    }

    private void ValidateTextureSizes(List<LoadedTexture> textures)
    {
        foreach (var texture in textures)
        {
            // Same space the packer reserves for a texture that sits alone in an atlas
            if (texture.Width + _padding * 3 > _maxWidth || texture.Height + _padding * 3 > _maxHeight)
            {
                throw new InvalidOperationException(
                    $"Texture '{texture.Name}' ({texture.Width}x{texture.Height}) is too large for atlas " +
                    $"(max size: {_maxWidth}x{_maxHeight}, padding: {_padding}).");
            }
        }
    }

    /// <summary>
    /// Loads a texture file to an SDL surface (without creating GPU texture).
    /// </summary>
    private async Task<nint> LoadTextureToSurfaceAsync(string path, CancellationToken cancellationToken)
    {
        var fullPath = AssetPaths.Resolve(path, _assetOptions);
        return await Task.Run(() =>
        {
            var surface = SDL3.Image.Load(fullPath);
            if (surface == nint.Zero)
            {
                _logger.LogError("Failed to load texture '{Path}': {Error}", path, SDL3.SDL.GetError());
            }
            return surface;
        }, cancellationToken);
    }

    /// <summary>
    /// Copies the outermost pixel row/column of a packed sprite region into the surrounding
    /// padding area. This prevents transparent-edge bleed when linear filtering samples
    /// outside the logical sprite boundary.
    /// </summary>
    private static unsafe void ExtrudeRegion(nint surface, int rx, int ry, int rw, int rh, int extrude)
    {
        if (rw <= 0 || rh <= 0 || extrude <= 0 || surface == nint.Zero) return;

        var s = System.Runtime.InteropServices.Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
        int surfaceWidth = s.Width;
        int surfaceHeight = s.Height;
        int pitch = s.Pitch;
        byte* pixels = (byte*)s.Pixels;

        if (pixels == null) return;

        int ext = Math.Min(extrude, Math.Min(rx, ry));
        if (ext <= 0) return;

        // Blit top edge
        for (int e = 1; e <= ext; e++)
        {
            int srcRow = ry;
            int dstRow = ry - e;
            if (dstRow < 0) break;
            Buffer.MemoryCopy(
                pixels + srcRow * pitch + rx * 4,
                pixels + dstRow * pitch + rx * 4,
                (nuint)(rw * 4),
                (nuint)(rw * 4));
        }

        // Blit bottom edge
        for (int e = 1; e <= ext; e++)
        {
            int srcRow = ry + rh - 1;
            int dstRow = ry + rh - 1 + e;
            if (dstRow >= surfaceHeight) break;
            Buffer.MemoryCopy(
                pixels + srcRow * pitch + rx * 4,
                pixels + dstRow * pitch + rx * 4,
                (nuint)(rw * 4),
                (nuint)(rw * 4));
        }

        // Blit left edge column-by-column
        for (int row = ry - ext; row < ry + rh + ext; row++)
        {
            if (row < 0 || row >= surfaceHeight) continue;
            byte* srcPixel = pixels + row * pitch + rx * 4;
            for (int e = 1; e <= ext; e++)
            {
                int dstCol = rx - e;
                if (dstCol < 0) break;
                byte* dstPixel = pixels + row * pitch + dstCol * 4;
                dstPixel[0] = srcPixel[0];
                dstPixel[1] = srcPixel[1];
                dstPixel[2] = srcPixel[2];
                dstPixel[3] = srcPixel[3];
            }
        }

        // Blit right edge column-by-column
        for (int row = ry - ext; row < ry + rh + ext; row++)
        {
            if (row < 0 || row >= surfaceHeight) continue;
            byte* srcPixel = pixels + row * pitch + (rx + rw - 1) * 4;
            for (int e = 1; e <= ext; e++)
            {
                int dstCol = rx + rw - 1 + e;
                if (dstCol >= surfaceWidth) break;
                byte* dstPixel = pixels + row * pitch + dstCol * 4;
                dstPixel[0] = srcPixel[0];
                dstPixel[1] = srcPixel[1];
                dstPixel[2] = srcPixel[2];
                dstPixel[3] = srcPixel[3];
            }
        }
    }

    private static int NextPowerOfTwo(int value)
    {
        if (value <= 0) return 1;

        value--;
        value |= value >> 1;
        value |= value >> 2;
        value |= value >> 4;
        value |= value >> 8;
        value |= value >> 16;
        return value + 1;
    }

    private record TextureEntry(string Path, string Name);
    private record LoadedTexture(string Name, nint Surface, int Width, int Height);
    private record PackedRegion(LoadedTexture Source, int X, int Y)
    {
        public string Name => Source.Name;
        public int Width => Source.Width;
        public int Height => Source.Height;
    }
}