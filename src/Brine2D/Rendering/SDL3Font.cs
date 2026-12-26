using Microsoft.Extensions.Logging;
using System.Threading;

namespace Brine2D.Rendering;

/// <summary>
/// SDL_ttf implementation of a font.
/// </summary>
public class SDL3Font : IFont
{
    private readonly ILogger<SDL3Font> _logger;
    private nint _fontHandle;
    private int _disposed;

    public string Name { get; }
    public int Size { get; }
    public bool IsLoaded => Volatile.Read(ref _fontHandle) != nint.Zero && _disposed == 0;

    /// <summary>
    /// Internal SDL font handle.
    /// </summary>
    internal nint Handle => Volatile.Read(ref _fontHandle);

    /// <summary>
    /// The real bold face used instead of synthetic bold, if one was assigned.
    /// </summary>
    public SDL3Font? BoldFont { get; private set; }

    /// <summary>
    /// The real italic face used instead of synthetic italic, if one was assigned.
    /// </summary>
    public SDL3Font? ItalicFont { get; private set; }

    /// <summary>
    /// The real bold-italic face used instead of synthetic bold-italic, if one was assigned.
    /// </summary>
    public SDL3Font? BoldItalicFont { get; private set; }

    /// <summary>
    /// Native handles of the assigned style faces that are still loaded.
    /// </summary>
    internal FontVariants Variants => new(
        BoldFont is { IsLoaded: true } bold ? bold.Handle : nint.Zero,
        ItalicFont is { IsLoaded: true } italic ? italic.Handle : nint.Zero,
        BoldItalicFont is { IsLoaded: true } boldItalic ? boldItalic.Handle : nint.Zero);

    internal SDL3Font(string name, int size, nint fontHandle, ILogger<SDL3Font> logger)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Size = size;
        _fontHandle = fontHandle;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Assigns real style faces for this font. Text that asks for bold or italic uses them instead of
    /// synthesizing the style. Pass <c>null</c> for a face you do not have. The caller keeps ownership of
    /// the faces and must keep them loaded while this font is in use.
    /// </summary>
    /// <param name="bold">Face for <see cref="Text.TextStyle.Bold"/>.</param>
    /// <param name="italic">Face for <see cref="Text.TextStyle.Italic"/>.</param>
    /// <param name="boldItalic">Face for bold and italic combined.</param>
    public void SetStyleVariants(SDL3Font? bold, SDL3Font? italic = null, SDL3Font? boldItalic = null)
    {
        BoldFont = bold;
        ItalicFont = italic;
        BoldItalicFont = boldItalic;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;

        var handle = Interlocked.Exchange(ref _fontHandle, nint.Zero);
        if (handle != nint.Zero)
        {
            SDL3.TTF.CloseFont(handle);
            _logger.LogDebug("Font unloaded: {Name} ({Size}pt)", Name, Size);
        }
    }
}