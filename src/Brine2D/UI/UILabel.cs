using Brine2D.Core;
using System.Numerics;
using Brine2D.Rendering;
using Brine2D.Rendering.Text;

namespace Brine2D.UI;

/// <summary>
/// Simple text label UI component.
/// </summary>
public class UILabel : IUIComponent, IAnchoredUIComponent
{
    public UITooltip? Tooltip { get; set; }
    public Vector2 Position { get; set; }

    /// <summary>
    /// Size of the label. Until a size is set the label sizes itself to its text on every render. Setting
    /// a size makes it the box that <see cref="TextAlignment"/> and <see cref="VerticalAlignment"/> align
    /// the text within, and turns <see cref="AutoSize"/> off.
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
    /// Text to display.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Text color.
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
    /// Horizontal alignment of the text within the box. Only applies when the label has a fixed
    /// <see cref="Size"/>. Defaults to <see cref="Rendering.Text.TextAlignment.Left"/>.
    /// </summary>
    public TextAlignment TextAlignment { get; set; } = TextAlignment.Left;

    /// <summary>
    /// Vertical alignment of the text within the box. Only applies when the label has a fixed
    /// <see cref="Size"/>. Defaults to <see cref="Rendering.Text.VerticalAlignment.Top"/>.
    /// </summary>
    public VerticalAlignment VerticalAlignment { get; set; } = VerticalAlignment.Top;

    /// <summary>
    /// Centres single-line text on its capital letters instead of the full line box when
    /// <see cref="VerticalAlignment"/> is <see cref="Rendering.Text.VerticalAlignment.Middle"/>. Fonts whose
    /// ascent and descent are uneven sit too high or low when the line box is centred. Text that spans
    /// several lines, or a font that reports no capital height, uses the line box.
    /// </summary>
    public bool CenterOnCapHeight { get; set; } = true;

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
    /// Fired when the label is clicked.
    /// </summary>
    public event Action? OnClick;

    private Vector2 _size;
    private bool _hasFixedSize;

    /// <summary>
    /// Creates a label at <paramref name="position"/> with the given <paramref name="text"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="IUIComponent.Size"/> is an approximation until the first <see cref="Render"/>
    /// call, so hit-testing before the first render may be slightly off.
    /// Both parameters default so <c>new UILabel()</c> works for anchor-driven/object-initializer use.
    /// </remarks>
    public UILabel(string text = "", Vector2 position = default)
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

        var options = CreateOptions(MaxWidth > 0f ? MaxWidth : null, TextAlignment.Left);
        _size = renderer.MeasureText(Text, options);
        renderer.DrawText(Text, Position.X, Position.Y, options);
    }

    private void RenderInBox(IRenderer renderer)
    {
        float blockWidth = MaxWidth > 0f ? MathF.Min(MaxWidth, _size.X) : _size.X;
        var options = CreateOptions(blockWidth > 0f ? blockWidth : null, TextAlignment);
        var textSize = renderer.MeasureText(Text, options);

        if (blockWidth <= 0f)
            blockWidth = textSize.X;

        float x = Position.X + TextAlignment switch
        {
            TextAlignment.Center => (_size.X - blockWidth) / 2f,
            TextAlignment.Right => _size.X - blockWidth,
            _ => 0f
        };

        float y = VerticalAlignment switch
        {
            VerticalAlignment.Middle => UITextLayout.CenteredTop(renderer, options, Text, textSize, Position.Y + _size.Y / 2f, CenterOnCapHeight),
            VerticalAlignment.Bottom => Position.Y + _size.Y - textSize.Y,
            _ => Position.Y
        };

        renderer.DrawText(Text, MathF.Round(x), MathF.Round(y), options);
    }

    private TextRenderOptions CreateOptions(float? maxWidth, TextAlignment horizontalAlign)
    {
        return new TextRenderOptions
        {
            Color = Color,
            Font = Font,
            MaxWidth = maxWidth,
            HorizontalAlign = horizontalAlign,
            OutlineThickness = OutlineThickness,
            OutlineColor = OutlineColor,
            ShadowOffset = ShadowOffset,
            ShadowColor = ShadowColor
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
