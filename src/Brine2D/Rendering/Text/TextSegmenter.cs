using System.Buffers;
using System.Text;

namespace Brine2D.Rendering.Text;

/// <summary>
/// Splits text into the units that word wrapping may move to the next line as a whole.
/// Latin text breaks after spaces; CJK ideographs and kana can break between any two characters,
/// except that closing punctuation stays on the previous line and opening brackets stay with the next character.
/// </summary>
internal static class TextSegmenter
{
    private static readonly SearchValues<char> ClosingPunctuation = SearchValues.Create(
        "\u3001\u3002\uFF0C\uFF0E\u30FB\uFF1A\uFF1B\uFF1F\uFF01\u309B\u309C\u30FD\u30FE\u309D\u309E\u3005\u3003" +
        "\uFF09\uFF3D\uFF5D\u3015\u3009\u300B\u300D\u300F\u3011\u3019\u3017\u301F\u2019\u201D\u2026\u2025\u30FC");

    private static readonly SearchValues<char> AsciiClosingPunctuation = SearchValues.Create("!),.:;?]}");

    private static readonly SearchValues<char> OpeningBrackets = SearchValues.Create(
        "\uFF08\uFF3B\uFF5B\u3014\u3008\u300A\u300C\u300E\u3010\u3016\u3018\u301D");

    private static readonly SearchValues<char> OpeningQuotes = SearchValues.Create("\u2018\u201C");

    /// <summary>
    /// Returns the length of the wrap unit at the start of <paramref name="text"/>, including a trailing space
    /// but excluding a newline. Returns 0 only when the text is empty or starts with a newline.
    /// </summary>
    public static int NextSegmentLength(ReadOnlySpan<char> text)
    {
        int position = 0;

        while (position < text.Length)
        {
            int length = Decode(text[position..], out int codePoint);
            if (!IsOpeningPunctuation(codePoint))
                break;

            position += length;
        }

        if (position < text.Length)
        {
            int length = Decode(text[position..], out int codePoint);
            if (IsIdeographic(codePoint))
            {
                position += length;
                return position + ClosingLength(text[position..]);
            }
        }

        while (position < text.Length)
        {
            int length = Decode(text[position..], out int codePoint);

            if (codePoint == '\n')
                break;

            if (codePoint == ' ')
            {
                position += length;
                break;
            }

            if (position > 0 && (IsIdeographic(codePoint) || IsOpeningBracket(codePoint)))
                break;

            position += length;
        }

        return position;
    }

    public static bool IsIdeographic(int codePoint) =>
        codePoint is >= 0x3040 and <= 0x312F
            or >= 0x31F0 and <= 0x31FF
            or >= 0x3400 and <= 0x4DBF
            or >= 0x4E00 and <= 0x9FFF
            or >= 0xF900 and <= 0xFAFF
            or >= 0x20000 and <= 0x3134F;

    private static int ClosingLength(ReadOnlySpan<char> text)
    {
        int position = 0;

        while (position < text.Length)
        {
            int length = Decode(text[position..], out int codePoint);
            if (!IsClosingPunctuation(codePoint) && !IsAsciiClosingPunctuation(codePoint))
                break;

            position += length;
        }

        return position;
    }

    private static bool IsClosingPunctuation(int codePoint) =>
        codePoint <= char.MaxValue && ClosingPunctuation.Contains((char)codePoint);

    private static bool IsAsciiClosingPunctuation(int codePoint) =>
        codePoint <= char.MaxValue && AsciiClosingPunctuation.Contains((char)codePoint);

    private static bool IsOpeningBracket(int codePoint) =>
        codePoint <= char.MaxValue && OpeningBrackets.Contains((char)codePoint);

    private static bool IsOpeningPunctuation(int codePoint) =>
        IsOpeningBracket(codePoint) || (codePoint <= char.MaxValue && OpeningQuotes.Contains((char)codePoint));

    private static int Decode(ReadOnlySpan<char> text, out int codePoint)
    {
        Rune.DecodeFromUtf16(text, out var rune, out int consumed);
        codePoint = rune.Value;
        return Math.Max(consumed, 1);
    }
}
