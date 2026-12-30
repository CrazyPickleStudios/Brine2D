using System.Numerics;
using Brine2D.Core;
using Brine2D.Rendering;
using Brine2D.Rendering.Text;

namespace Brine2D.UI;

/// <summary>
/// A text label that renders markup through <see cref="TextRenderOptions.ParseMarkup"/>.
/// Use instead of <see cref="UILabel"/> when you need inline colour, bold/italic,
/// word-wrap, or alignment.
/// </summary>
public class UIRichTextLabel : IUIComponent, IAnchoredUIComponent, IUIAutoSized
{
    public UITooltip? Tooltip { get; set; }
    public Vector2 Position { get; set; }

    /// <summary>
    /// Size of the label. Until a size is set the label sizes itself to its text on every render. Setting
    /// a size makes it the box that <see cref="HorizontalAlign"/> and <see cref="VerticalAlign"/> align the
    /// text within, and turns <see cref="AutoSize"/> off.
    /// </summary>
    public Vector2 Size
    {
        get => _size;
        set
        {
            _size = value;
            _hasFixedSize = true;
        }
    }

    /// <summary>
    /// True while the label sizes itself to its text. Set to false to keep the current <see cref="Size"/> as
    /// a fixed box, or to true to go back to sizing from the text.
    /// </summary>
    public bool AutoSize
    {
        get => !_hasFixedSize;
        set => _hasFixedSize = !value;
    }
    public bool Visible { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public int TabIndex { get; set; } = int.MaxValue;
    public int ZOrder { get; set; } = 0;
    public string? Name { get; set; }

    /// <inheritdoc />
    public UIAnchor Anchor { get; set; } = UIAnchor.TopLeft;

    /// <inheritdoc />
    public Vector2 AnchorOffset { get; set; }

    /// <summary>
    /// Markup text to display. Parsed according to <see cref="MarkupParser"/>.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Default text colour (applied where no inline colour tag overrides it).
    /// </summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// Font to use for rendering. When null, the renderer's default font is used.
    /// </summary>
    public IFont? Font { get; set; }

    /// <summary>
    /// Maximum pixel width before text wraps. 0 = no wrapping, except in a fixed-size label, where text
    /// wraps at the width of the box.
    /// </summary>
    public float MaxWidth { get; set; } = 0f;

    /// <summary>
    /// Maximum pixel height for vertical alignment. 0 = no constraint. Ignored in a fixed-size label, where
    /// the box height is used and text is never clipped.
    /// </summary>
    public float MaxHeight { get; set; } = 0f;

    /// <summary>
    /// Horizontal text alignment within <see cref="MaxWidth"/>, or within the box when the label has a fixed
    /// <see cref="Size"/>. Otherwise only meaningful when <see cref="MaxWidth"/> is non-zero.
    /// </summary>
    public TextAlignment HorizontalAlign { get; set; } = TextAlignment.Left;

    /// <summary>
    /// Vertical alignment within <see cref="MaxHeight"/>, or within the box when the label has a fixed
    /// <see cref="Size"/>. Otherwise only meaningful when <see cref="MaxHeight"/> is non-zero.
    /// </summary>
    public VerticalAlignment VerticalAlign { get; set; } = VerticalAlignment.Top;

    /// <summary>
    /// Centres single-line text on its capital letters instead of the full line box when the label has a
    /// fixed <see cref="Size"/> and <see cref="VerticalAlign"/> is
    /// <see cref="VerticalAlignment.Middle"/>. Metrics come from the label's font, so set this to false
    /// when inline markup changes the text size.
    /// </summary>
    public bool CenterOnCapHeight { get; set; } = true;

    /// <summary>
    /// Line spacing multiplier (1.0 = normal, 1.2 = 120% spacing).
    /// </summary>
    public float LineSpacing { get; set; } = 1.2f;

    /// <summary>
    /// Outline thickness in pixels. 0 disables the outline.
    /// </summary>
    public float OutlineThickness { get; set; }

    /// <summary>
    /// Outline colour. Only used when <see cref="OutlineThickness"/> is greater than 0.
    /// </summary>
    public Color OutlineColor { get; set; } = Color.Black;

    /// <summary>
    /// Drop-shadow offset in pixels. Null disables the shadow.
    /// </summary>
    public Vector2? ShadowOffset { get; set; }

    /// <summary>
    /// Drop-shadow colour. Only used when <see cref="ShadowOffset"/> is non-null.
    /// </summary>
    public Color ShadowColor { get; set; } = new Color(0, 0, 0, 128);

    /// <summary>
    /// The markup parser to use. When null, the renderer falls back to its default
    /// BBCode parser.
    /// </summary>
    public IMarkupParser? MarkupParser { get; set; }

    /// <summary>
    /// Fired when the label is clicked.
    /// </summary>
    public event Action? OnClick;

    private Vector2 _size;
    private bool _hasFixedSize;

    /// <summary>
    /// Creates a rich text label at <paramref name="position"/>.
    /// </summary>
    public UIRichTextLabel(string text, Vector2 position)
    {
        Text = text;
        Position = position;
        _size = new Vector2(text.Length * 8, 16);
    }

    public void Update(float deltaTime)
    {
    }

    public void Render(IRenderer renderer)
    {
        if (!Visible || string.IsNullOrEmpty(Text)) return;

        if (_hasFixedSize)
        {
            RenderInBox(renderer);
            return;
        }

        var options = CreateAutoSizeOptions();

        _size = renderer.MeasureText(Text, options);
        renderer.DrawText(Text, Position.X, Position.Y, options);
    }

    void IUIAutoSized.RefreshAutoSize(IRenderer renderer)
    {
        if (_hasFixedSize || string.IsNullOrEmpty(Text)) return;

        _size = renderer.MeasureText(Text, CreateAutoSizeOptions());
    }

    private TextRenderOptions CreateAutoSizeOptions() =>
        CreateOptions(
            MaxWidth > 0f ? MaxWidth : null,
            MaxHeight > 0f ? MaxHeight : null,
            HorizontalAlign,
            VerticalAlign);

    private void RenderInBox(IRenderer renderer)
    {
        float blockWidth = UITextLayout.BlockWidth(MaxWidth, _size.X);
        var options = CreateOptions(blockWidth > 0f ? blockWidth : null, null, HorizontalAlign, VerticalAlignment.Top);
        var origin = UITextLayout.PlaceInBox(renderer, options, Text, Position, _size, blockWidth, HorizontalAlign, VerticalAlign, CenterOnCapHeight);

        renderer.DrawText(Text, origin.X, origin.Y, options);
    }

    private TextRenderOptions CreateOptions(float? maxWidth, float? maxHeight, TextAlignment horizontalAlign, VerticalAlignment verticalAlign)
    {
        return new TextRenderOptions
        {
            Color = Color,
            Font = Font,
            MaxWidth = maxWidth,
            MaxHeight = maxHeight,
            HorizontalAlign = horizontalAlign,
            VerticalAlign = verticalAlign,
            LineSpacing = LineSpacing,
            OutlineThickness = OutlineThickness,
            OutlineColor = OutlineColor,
            ShadowOffset = ShadowOffset,
            ShadowColor = ShadowColor,
            ParseMarkup = true,
            MarkupParser = MarkupParser
        };
    }

    public bool Contains(Vector2 screenPosition)
    {
        return screenPosition.X >= Position.X &&
               screenPosition.X <= Position.X + Size.X &&
               screenPosition.Y >= Position.Y &&
               screenPosition.Y <= Position.Y + Size.Y;
    }

    internal bool HasOnClick => OnClick != null;

    internal void Click()
    {
        if (Enabled)
            OnClick?.Invoke();
    }
}
