using System.Buffers;
using System.Text;
using Brine2D.Rendering.Text;
using SDL3;

namespace Brine2D.Rendering;

/// <summary>
/// A primary font copy sized and styled for one use, with fallback font copies attached, plus the
/// width and shaped-text caches that belong to it.
/// </summary>
internal sealed class FontStack : IDisposable
{
    private const int MaxWidthEntries = 4096;
    private const int StackAllocBytes = 512;

    private readonly List<nint> _fallbackFonts = new();
    private readonly Dictionary<string, float> _widths = new();
    private readonly Dictionary<string, float>.AlternateLookup<ReadOnlySpan<char>> _widthLookup;
    private readonly Dictionary<string, CachedText> _texts = new();
    private readonly Dictionary<string, CachedText>.AlternateLookup<ReadOnlySpan<char>> _textLookup;
    private readonly Dictionary<string, CachedText> _leftToRightTexts = new();
    private readonly Dictionary<string, CachedText>.AlternateLookup<ReadOnlySpan<char>> _leftToRightLookup;

    private CachedText? _newestText;
    private CachedText? _oldestText;
    private bool _disposed;

    private FontStack(nint font)
    {
        Font = font;
        _widthLookup = _widths.GetAlternateLookup<ReadOnlySpan<char>>();
        _textLookup = _texts.GetAlternateLookup<ReadOnlySpan<char>>();
        _leftToRightLookup = _leftToRightTexts.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public nint Font { get; }

    public float Ascent { get; private set; }

    public float Height { get; private set; }

    public float CapHeight { get; private set; }

    public long LastUsedFrame { get; set; }

    public int TextCount => _texts.Count + _leftToRightTexts.Count;

    public static FontStack? Create(nint primary, IReadOnlyList<nint> fallbacks, float size, TextStyle style, string? language = null)
    {
        nint font = TTF.CopyFont(primary);
        if (font == 0)
            return null;

        var stack = new FontStack(font);
        var flags = ToFontStyle(style);

        TTF.SetFontSize(font, size);
        TTF.SetFontStyle(font, flags);
        ApplyLanguage(font, language);

        foreach (var fallback in fallbacks)
        {
            nint copy = TTF.CopyFont(fallback);
            if (copy == 0)
                continue;

            TTF.SetFontSize(copy, size);
            TTF.SetFontStyle(copy, flags);
            ApplyLanguage(copy, language);

            if (TTF.AddFallbackFont(font, copy))
                stack._fallbackFonts.Add(copy);
            else
                TTF.CloseFont(copy);
        }

        stack.Ascent = TTF.GetFontAscent(font);
        stack.Height = TTF.GetFontHeight(font);
        stack.CapHeight = TTF.GetGlyphMetrics(font, 'H', out _, out _, out _, out int capTop, out _) ? capTop : 0;
        return stack;
    }

    public float MeasureWidth(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty || _disposed)
            return 0f;

        if (_widthLookup.TryGetValue(text, out float cached))
            return cached;

        var runs = ScriptItemizer.Itemize(text);
        float width = 0f;

        if (runs == null)
        {
            width = MeasureShaped(text);
        }
        else
        {
            foreach (var run in runs)
                width += MeasureShaped(text.Slice(run.Start, run.Length));
        }

        if (_widths.Count >= MaxWidthEntries)
            _widths.Clear();

        _widthLookup.TryAdd(text, width);
        return width;
    }

    private unsafe float MeasureShaped(ReadOnlySpan<char> text)
    {
        int maxBytes = Encoding.UTF8.GetMaxByteCount(text.Length);
        byte[]? rented = null;
        Span<byte> buffer = maxBytes <= StackAllocBytes
            ? stackalloc byte[StackAllocBytes]
            : (rented = ArrayPool<byte>.Shared.Rent(maxBytes));

        try
        {
            int length = Encoding.UTF8.GetBytes(text, buffer);
            fixed (byte* bytes = buffer)
            {
                if (TTF.GetStringSize(Font, bytes, (nuint)length, out int w, out _))
                    return w;
            }
        }
        finally
        {
            if (rented != null)
                ArrayPool<byte>.Shared.Return(rented);
        }

        return 0f;
    }

    // A string can be shaped in two directions, so forced left-to-right texts are cached apart from the rest.
    public bool TryGetText(ReadOnlySpan<char> text, long frame, bool forceLeftToRight, out nint ttfText)
    {
        var lookup = forceLeftToRight ? _leftToRightLookup : _textLookup;

        if (lookup.TryGetValue(text, out var cached))
        {
            if (cached.LastUsedFrame != frame)
            {
                cached.LastUsedFrame = frame;
                MoveToNewest(cached);
            }

            ttfText = cached.Handle;
            return true;
        }

        ttfText = 0;
        return false;
    }

    public void AddText(string text, nint ttfText, long frame, bool forceLeftToRight)
    {
        var table = forceLeftToRight ? _leftToRightTexts : _texts;
        if (table.Remove(text, out var replaced))
        {
            Unlink(replaced);
            TTF.DestroyText(replaced.Handle);
        }

        var cached = new CachedText { Key = text, Handle = ttfText, LastUsedFrame = frame, LeftToRight = forceLeftToRight };
        table[text] = cached;
        LinkNewest(cached);
    }

    // The list runs from newest to oldest use, so only entries that actually expire are visited.
    public int EvictTexts(long frame, int maxAgeFrames, int maxCount)
    {
        int removed = 0;

        while (_oldestText is { } oldest
            && oldest.LastUsedFrame < frame
            && (frame - oldest.LastUsedFrame > maxAgeFrames || TextCount > maxCount))
        {
            removed += RemoveText(oldest) ? 1 : 0;
        }

        return removed;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        foreach (var cached in _texts.Values)
            TTF.DestroyText(cached.Handle);

        foreach (var cached in _leftToRightTexts.Values)
            TTF.DestroyText(cached.Handle);

        _texts.Clear();
        _leftToRightTexts.Clear();
        _newestText = null;
        _oldestText = null;
        _widths.Clear();

        TTF.CloseFont(Font);

        foreach (var fallback in _fallbackFonts)
            TTF.CloseFont(fallback);

        _fallbackFonts.Clear();
    }

    private static void ApplyLanguage(nint font, string? language)
    {
        if (!string.IsNullOrWhiteSpace(language))
            TTF.SetFontLanguage(font, language);
    }

    private static TTF.FontStyleFlags ToFontStyle(TextStyle style)
    {
        var flags = TTF.FontStyleFlags.Normal;

        if ((style & TextStyle.Bold) != 0)
            flags |= TTF.FontStyleFlags.Bold;

        if ((style & TextStyle.Italic) != 0)
            flags |= TTF.FontStyleFlags.Italic;

        return flags;
    }

    private bool RemoveText(CachedText cached)
    {
        var table = cached.LeftToRight ? _leftToRightTexts : _texts;
        Unlink(cached);

        if (!table.Remove(cached.Key))
            return false;

        TTF.DestroyText(cached.Handle);
        return true;
    }

    private void LinkNewest(CachedText cached)
    {
        cached.Older = _newestText;
        cached.Newer = null;

        if (_newestText != null)
            _newestText.Newer = cached;

        _newestText = cached;
        _oldestText ??= cached;
    }

    private void Unlink(CachedText cached)
    {
        if (cached.Newer != null)
            cached.Newer.Older = cached.Older;
        else if (_newestText == cached)
            _newestText = cached.Older;

        if (cached.Older != null)
            cached.Older.Newer = cached.Newer;
        else if (_oldestText == cached)
            _oldestText = cached.Newer;

        cached.Newer = null;
        cached.Older = null;
    }

    private void MoveToNewest(CachedText cached)
    {
        if (_newestText == cached)
            return;

        Unlink(cached);
        LinkNewest(cached);
    }

    private sealed class CachedText
    {
        public required string Key { get; init; }

        public nint Handle { get; init; }

        public bool LeftToRight { get; init; }

        public long LastUsedFrame { get; set; }

        public CachedText? Newer { get; set; }

        public CachedText? Older { get; set; }
    }
}
