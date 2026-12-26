using Brine2D.Rendering.Text;

namespace Brine2D.Rendering;

/// <summary>
/// Native handles of the real bold, italic and bold-italic faces that belong to one primary font.
/// A zero handle means the face is missing and the style is synthesized instead.
/// </summary>
internal readonly record struct FontVariants(nint Bold, nint Italic, nint BoldItalic)
{
    public static FontVariants None => default;

    /// <summary>
    /// Picks the face to use for a style and the style flags SDL_ttf must still synthesize on it.
    /// </summary>
    public (nint Face, TextStyle Synthetic) Resolve(nint primary, TextStyle style)
    {
        style &= TextStyle.Bold | TextStyle.Italic;

        switch (style)
        {
            case TextStyle.Bold:
                return Bold != 0 ? (Bold, TextStyle.Normal) : (primary, style);

            case TextStyle.Italic:
                return Italic != 0 ? (Italic, TextStyle.Normal) : (primary, style);

            case TextStyle.Bold | TextStyle.Italic:
                if (BoldItalic != 0)
                    return (BoldItalic, TextStyle.Normal);

                if (Bold != 0)
                    return (Bold, TextStyle.Italic);

                if (Italic != 0)
                    return (Italic, TextStyle.Bold);

                return (primary, style);

            default:
                return (primary, TextStyle.Normal);
        }
    }
}
