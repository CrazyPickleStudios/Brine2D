using Brine2D.Assets;
using Microsoft.Extensions.Logging;

namespace Brine2D.Rendering;

/// <summary>
/// SDL_ttf implementation of font loader.
/// </summary>
public class SDL3FontLoader : IFontLoader
{
    private readonly ILogger<SDL3FontLoader> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly AssetOptions? _assetOptions;
    private readonly List<SDL3Font> _loadedFonts = new();
    private readonly Lock _fontsLock = new();
    private bool _initialized;
    private int _disposed;

    public SDL3FontLoader(
        ILogger<SDL3FontLoader> logger,
        ILoggerFactory loggerFactory,
        AssetOptions? assetOptions = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        _assetOptions = assetOptions;
        
        Initialize();
    }

    private void Initialize()
    {
        if (_initialized) return;
        _loadedFonts.Clear();
        _logger.LogInformation("Initializing SDL_ttf");

        // libSDL3_ttf links against the SDL3 soname, which Linux and macOS only resolve once SDL3 itself is loaded.
        _ = SDL3.SDL.GetVersion();

        if (!SDL3.TTF.Init())
        {
            var error = SDL3.SDL.GetError();
            _logger.LogError("Failed to initialize SDL_ttf: {Error}", error);
            throw new InvalidOperationException($"Failed to initialize SDL_ttf: {error}");
        }

        _initialized = true;
        _logger.LogInformation("SDL_ttf initialized successfully");
    }

    public async Task<IFont> LoadFontAsync(string path, int size, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() => LoadFont(path, size), cancellationToken);
    }

    public IFont LoadFont(string path, int size)
    {
        ObjectDisposedException.ThrowIf(_disposed == 1, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetPaths.Resolve(path, _assetOptions);

        if (!File.Exists(path))
            throw new FileNotFoundException($"Font file not found: {path}", path);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        _logger.LogDebug("Loading font: {Path} at {Size}pt", path, size);

        var fontHandle = SDL3.TTF.OpenFont(path, size);

        if (fontHandle == nint.Zero)
        {
            var error = SDL3.SDL.GetError();
            _logger.LogError("Failed to load font {Path}: {Error}", path, error);
            throw new InvalidOperationException($"Failed to load font: {error}");
        }

        var font = new SDL3Font(path, size, fontHandle, _loggerFactory.CreateLogger<SDL3Font>());
        lock (_fontsLock)
        {
            _loadedFonts.Add(font);
        }

        _logger.LogDebug("Font loaded: {Path} at {Size}pt", path, size);
        return font;
    }

    public void UnloadFont(IFont font)
    {
        if (font is SDL3Font sdlFont)
        {
            lock (_fontsLock)
            {
                _loadedFonts.Remove(sdlFont);
            }
            sdlFont.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;

        List<SDL3Font> fonts;
        lock (_fontsLock)
        {
            fonts = [.._loadedFonts];
            _loadedFonts.Clear();
        }

        foreach (var font in fonts)
            font.Dispose();

        if (_initialized)
        {
            SDL3.TTF.Quit();
            _initialized = false;
        }
    }
}