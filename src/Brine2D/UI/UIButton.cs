using Brine2D.Core;
using System.Numerics;
using Brine2D.Rendering;
using Brine2D.Rendering.Text;

namespace Brine2D.UI;

/// <summary>
/// Interactive button UI component.
/// </summary>
public class UIButton : IUIComponent, IAnchoredUIComponent
{
    public UITooltip? Tooltip { get; set; }
    public Vector2 Position { get; set; }
    public Vector2 Size { get; set; }
    public bool Visible { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public int TabIndex { get; set; } = int.MaxValue;
        public bool Focusable { get; set; } = true;
    public int ZOrder { get; set; } = 0;
    public string? Name { get; set; }

    /// <inheritdoc />
    public UIAnchor Anchor { get; set; } = UIAnchor.TopLeft;

    /// <inheritdoc />
    public Vector2 AnchorOffset { get; set; }

    /// <summary>
    /// Button text.
    /// </summary>
    public string Text { get; set; } = string.Empty;

        /// <summary>
        /// Optional font for rendering text (null = renderer default).
        /// </summary>
        public IFont? Font { get; set; }

    /// <summary>
    /// Normal state color.
    /// </summary>
    public Color NormalColor { get; set; } = new Color(70, 70, 70, 255);

    /// <summary>
    /// Hover state color.
    /// </summary>
    public Color HoverColor { get; set; } = new Color(90, 90, 90, 255);

    /// <summary>
    /// Pressed state color.
    /// </summary>
    public Color PressedColor { get; set; } = new Color(50, 50, 50, 255);

    /// <summary>
    /// Color used when the button is disabled.
    /// </summary>
    public Color DisabledColor { get; set; } = new Color(60, 60, 60, 180);

    /// <summary>
    /// Text color.
    /// </summary>
    public Color TextColor { get; set; } = Color.White;

    /// <summary>
    /// Horizontal text alignment. Defaults to <see cref="TextAlignment.Center"/>.
    /// </summary>
    public TextAlignment TextAlignment { get; set; } = TextAlignment.Center;

    /// <summary>
    /// Pixels between the text and the button edge when alignment is
    /// <see cref="TextAlignment.Left"/> or <see cref="TextAlignment.Right"/>.
    /// Ignored for <see cref="TextAlignment.Center"/>.
    /// </summary>
    public float TextPadding { get; set; } = 8f;

    /// <summary>
    /// Centres single-line text vertically on the capital letters instead of the full line box. Fonts
    /// whose ascent and descent are uneven sit too high or low when the line box is centred. Text that
    /// spans several lines, or a font that reports no capital height, uses the line box.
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
    /// Optional icon drawn before the text, or alone when <see cref="Text"/> is empty. The icon and
    /// text are positioned as one group using <see cref="TextAlignment"/>.
    /// </summary>
    public ITexture? Icon { get; set; }

    /// <summary>
    /// Region of <see cref="Icon"/> to draw, for icons packed into a texture atlas. Null draws the whole texture.
    /// </summary>
    public Rectangle? IconSourceRect { get; set; }

    /// <summary>
    /// Size the icon is drawn at. Null uses the size of the icon region.
    /// </summary>
    public Vector2? IconSize { get; set; }

    /// <summary>
    /// Tint applied to the icon while the button is enabled.
    /// </summary>
    public Color IconTint { get; set; } = Color.White;

    /// <summary>
    /// Pixels between the icon and the text.
    /// </summary>
    public float IconSpacing { get; set; } = 8f;

    /// <summary>
    /// Flips the icon horizontally and/or vertically, so one arrow image serves both directions.
    /// </summary>
    public SpriteFlip IconFlip { get; set; }

    /// <summary>
    /// Offset applied to the text and icon while the button is not pressed (idle, hovered or disabled), for
    /// button art whose face sits above or below the centre of the texture. Defaults to no offset.
    /// </summary>
    public Vector2 NormalContentOffset { get; set; }

    /// <summary>
    /// Offset applied to the text and icon while the button is pressed, so content follows a pressed
    /// texture that sits lower. It replaces <see cref="NormalContentOffset"/> rather than adding to it.
    /// Defaults to no offset.
    /// </summary>
    public Vector2 PressedContentOffset { get; set; }

    /// <summary>
    /// Draws the button as pressed (texture, colour and content offset) whatever the mouse is doing, so
    /// game code can show a keyboard or gamepad press. It does not raise <see cref="OnClick"/> and has no
    /// effect while the button is disabled.
    /// </summary>
    public bool ForcePressed { get; set; }

    /// <summary>
    /// Event fired when button is clicked.
    /// </summary>
    public event Action? OnClick;

    /// <summary>
    /// Event fired when the button is right-clicked.
    /// </summary>
    public event Action? OnRightClick;

    /// <summary>
    /// Event fired when the mouse cursor enters the button bounds.
    /// </summary>
    public event Action? OnHoverEnter;

    /// <summary>
    /// Event fired when the mouse cursor leaves the button bounds.
    /// </summary>
    public event Action? OnHoverExit;

    /// <summary>
    /// Event fired when this button gains keyboard focus.
    /// </summary>
    public event Action? OnFocusGained;

    /// <summary>
    /// Event fired when this button loses keyboard focus.
    /// </summary>
    public event Action? OnFocusLost;

    private bool _isHovered;
    private bool _isPressed;
    private bool _isFocused;

    /// <summary>
    /// True while the pointer is over the button and it is enabled, so game code can react (for example to
    /// stop a pulse animation) without hit-testing the mouse itself.
    /// </summary>
    public bool IsHovered => Enabled && _isHovered;

    /// <summary>
    /// True while the pointer is held down on the button and it is enabled. <see cref="ForcePressed"/> is
    /// separate and does not change this.
    /// </summary>
    public bool IsPressed => Enabled && _isPressed;

    /// <summary>
    /// Whether this button currently has keyboard focus.
    /// </summary>
    public bool IsFocused => _isFocused;

    /// <summary>
    /// Color of the focus ring drawn when the button has keyboard focus.
    /// </summary>
    public Color FocusColor { get; set; } = new Color(120, 180, 255);

    /// <summary>
    /// Optional nine-slice texture for the normal (idle) state. Replaces the solid
    /// <see cref="NormalColor"/> fill when set.
    /// </summary>
    public ITexture? NormalTexture { get; set; }

    /// <summary>
    /// Optional nine-slice texture for the hover state. Falls back to
    /// <see cref="NormalTexture"/> when <c>null</c>.
    /// </summary>
    public ITexture? HoverTexture { get; set; }

    /// <summary>
    /// Optional nine-slice texture for the pressed state. Falls back to
    /// <see cref="NormalTexture"/> when <c>null</c>.
    /// </summary>
    public ITexture? PressedTexture { get; set; }

    /// <summary>
    /// Optional nine-slice texture for the disabled state. Falls back to
    /// <see cref="NormalTexture"/> when <c>null</c>.
    /// </summary>
    public ITexture? DisabledTexture { get; set; }

    /// <summary>
    /// Nine-slice border insets (texels) shared by all state textures.
    /// </summary>
    public NineSliceBorder TextureBorder { get; set; }

    /// <summary>
    /// Tint color applied to the active state texture.
    /// </summary>
    public Color TextureTint { get; set; } = Color.White;

    /// <summary>
    /// Default button size used when <paramref name="size"/> is not specified, so an
    /// anchor-driven/object-initializer <c>new UIButton()</c> is never invisibly zero-size.
    /// </summary>
    public static readonly Vector2 DefaultSize = new Vector2(120, 40);

    public UIButton(string text = "", Vector2 position = default, Vector2? size = null)
    {
        Text = text;
        Position = position;
        Size = size ?? DefaultSize;
    }

    public void Update(float deltaTime)
    {
    }

    public void Render(IRenderer renderer)
    {
        if (!Visible) return;

        bool pressed = IsVisuallyPressed;

        var currentColor = !Enabled ? DisabledColor :
                          pressed ? PressedColor :
                          _isHovered ? HoverColor :
                          NormalColor;

        var activeTexture = !Enabled ? (DisabledTexture ?? NormalTexture) :
                            pressed ? (PressedTexture ?? NormalTexture) :
                            _isHovered ? (HoverTexture ?? NormalTexture) :
                            NormalTexture;

        if (activeTexture != null)
            renderer.DrawNineSlice(activeTexture, new Rectangle(Position.X, Position.Y, Size.X, Size.Y), TextureBorder, TextureTint);
        else
            renderer.DrawRectangleFilled(Position.X, Position.Y, Size.X, Size.Y, currentColor);

        // A textured button already carries its own border art, so only the focus ring is drawn over it.
        if (activeTexture == null || _isFocused)
        {
            var borderColor = _isFocused ? FocusColor :
                              Enabled ? new Color(150, 150, 150) : new Color(100, 100, 100);
            renderer.DrawRectangleFilled(Position.X, Position.Y, Size.X, 2f, borderColor);
            renderer.DrawRectangleFilled(Position.X, Position.Y + Size.Y - 2f, Size.X, 2f, borderColor);
            renderer.DrawRectangleFilled(Position.X, Position.Y, 2f, Size.Y, borderColor);
            renderer.DrawRectangleFilled(Position.X + Size.X - 2f, Position.Y, 2f, Size.Y, borderColor);
        }

        RenderContent(renderer);
    }

    private void RenderContent(IRenderer renderer)
    {
        bool hasText = !string.IsNullOrEmpty(Text);
        var iconSize = Icon != null ? ResolveIconSize() : Vector2.Zero;
        bool hasIcon = iconSize.X > 0f && iconSize.Y > 0f;
        if (!hasText && !hasIcon)
            return;

        var offset = IsVisuallyPressed ? PressedContentOffset : NormalContentOffset;
        float centerY = Position.Y + Size.Y / 2f + offset.Y;

        var textColor = Enabled ? TextColor : new Color(100, 100, 100);
        var options = new TextRenderOptions
        {
            Color = textColor,
            Font = Font,
            LineSpacing = 1.0f,
            OutlineThickness = OutlineThickness,
            OutlineColor = OutlineColor,
            ShadowOffset = ShadowOffset,
            ShadowColor = ShadowColor
        };

        var textSize = hasText ? renderer.MeasureText(Text, options) : Vector2.Zero;
        float groupWidth = (hasIcon ? iconSize.X : 0f) + (hasIcon && hasText ? IconSpacing : 0f) + textSize.X;

        float groupX = TextAlignment switch
        {
            TextAlignment.Left  => Position.X + TextPadding,
            TextAlignment.Right => Position.X + Size.X - groupWidth - TextPadding,
            _                   => Position.X + (Size.X - groupWidth) / 2f
        } + offset.X;

        float contentX = groupX;
        if (hasIcon)
        {
            var iconPosition = new Vector2(MathF.Round(contentX), MathF.Round(centerY - iconSize.Y / 2f));
            DrawIcon(renderer, iconPosition, iconSize);
            contentX += iconSize.X + IconSpacing;
        }

        if (hasText)
        {
            float textY = MathF.Round(UITextLayout.CenteredTop(renderer, options, Text, textSize, centerY, CenterOnCapHeight));
            renderer.DrawText(Text, MathF.Round(contentX), textY, options);
        }
    }

    private bool IsVisuallyPressed => Enabled && (_isPressed || ForcePressed);

    private Vector2 ResolveIconSize()
    {
        if (IconSize.HasValue)
            return IconSize.Value;

        return IconSourceRect is { } region
            ? new Vector2(region.Width, region.Height)
            : new Vector2(Icon!.Width, Icon.Height);
    }

    private void DrawIcon(IRenderer renderer, Vector2 position, Vector2 size)
    {
        var source = IconSourceRect ?? new Rectangle(0, 0, Icon!.Width, Icon.Height);
        if (source.Width <= 0f || source.Height <= 0f)
            return;

        renderer.DrawTexture(
            Icon!,
            position,
            source,
            Vector2.Zero,
            0f,
            new Vector2(size.X / source.Width, size.Y / source.Height),
            Enabled ? IconTint : new Color(100, 100, 100),
            IconFlip);
    }

    public bool Contains(Vector2 screenPosition)
    {
        return screenPosition.X >= Position.X &&
               screenPosition.X <= Position.X + Size.X &&
               screenPosition.Y >= Position.Y &&
               screenPosition.Y <= Position.Y + Size.Y;
    }

    internal void SetHovered(bool hovered)
    {
        bool newHovered = hovered && Enabled;
        if (newHovered != _isHovered)
        {
            _isHovered = newHovered;
            if (_isHovered) OnHoverEnter?.Invoke();
            else OnHoverExit?.Invoke();
        }
    }

    internal void SetPressed(bool pressed)
    {
        _isPressed = pressed && Enabled;
    }

    internal void Click()
    {
        if (Enabled)
            OnClick?.Invoke();
    }

    internal void RightClick()
    {
        if (Enabled)
            OnRightClick?.Invoke();
    }

    internal void SetFocused(bool focused)
    {
        bool newFocused = focused && Enabled;
        if (newFocused == _isFocused) return;
        _isFocused = newFocused;
        if (_isFocused) OnFocusGained?.Invoke();
        else OnFocusLost?.Invoke();
    }
}