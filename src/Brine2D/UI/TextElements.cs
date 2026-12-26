using System.Globalization;

namespace Brine2D.UI;

/// <summary>
/// Caret and editing helpers that treat a user-perceived character (a Unicode grapheme cluster)
/// as one unit, so surrogate pairs, combining marks, emoji sequences and CRLF are never split.
/// All indices are UTF-16 offsets into the string.
/// </summary>
internal static class TextElements
{
    public static int Count(ReadOnlySpan<char> text)
    {
        int count = 0;
        int position = 0;
        while (position < text.Length)
        {
            position += StringInfo.GetNextTextElementLength(text[position..]);
            count++;
        }

        return count;
    }

    /// <summary>
    /// Returns the offsets at which text elements start, followed by the string length.
    /// An empty string yields a single entry of 0.
    /// </summary>
    public static int[] GetBoundaries(string text)
    {
        var boundaries = new List<int>(text.Length + 1) { 0 };
        int position = 0;
        while (position < text.Length)
        {
            position += StringInfo.GetNextTextElementLength(text.AsSpan(position));
            boundaries.Add(position);
        }

        return [.. boundaries];
    }

    /// <summary>
    /// Clamps <paramref name="index"/> to the string and moves it back to the start of the text
    /// element it falls inside.
    /// </summary>
    public static int Snap(string text, int index)
    {
        if (index <= 0) return 0;
        if (index >= text.Length) return text.Length;

        Locate(text, index, out int start, out _);
        return start;
    }

    /// <summary>
    /// Returns the start of the text element that ends at or contains the character before
    /// <paramref name="index"/>, or 0 when there is none.
    /// </summary>
    public static int Previous(string text, int index)
    {
        if (index <= 0) return 0;
        if (index > text.Length) index = text.Length;

        Locate(text, index - 1, out int start, out _);
        return start;
    }

    /// <summary>
    /// Returns the end of the text element that contains <paramref name="index"/>, or the string
    /// length when there is none.
    /// </summary>
    public static int Next(string text, int index)
    {
        if (index >= text.Length) return text.Length;
        if (index < 0) index = 0;

        Locate(text, index, out _, out int end);
        return end;
    }

    private static void Locate(string text, int index, out int start, out int end)
    {
        int position = 0;
        while (position < text.Length)
        {
            int length = StringInfo.GetNextTextElementLength(text.AsSpan(position));
            if (index < position + length)
            {
                start = position;
                end = position + length;
                return;
            }

            position += length;
        }

        start = end = text.Length;
    }
}
