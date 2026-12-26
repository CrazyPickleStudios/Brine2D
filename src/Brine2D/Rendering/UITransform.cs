using System.Numerics;

namespace Brine2D.Rendering;

/// <summary>
/// Maps design coordinates to window output pixels for the UI phase, which draws at native resolution
/// while keeping coordinates in design units.
/// </summary>
/// <param name="Scale">Output pixels per design unit on each axis.</param>
/// <param name="Offset">Output pixel position of the design origin.</param>
internal readonly record struct UITransform(Vector2 Scale, Vector2 Offset)
{
    public static UITransform Identity => new(Vector2.One, Vector2.Zero);

    /// <summary>
    /// The transform that places the visible part of the design resolution into the layout's destination
    /// rectangle. An invalid layout, such as a minimized window, gives <see cref="Identity"/>.
    /// </summary>
    public static UITransform From(in ViewportLayout layout)
    {
        if (!layout.IsValid)
            return Identity;

        var scale = layout.Scale;
        return new UITransform(
            scale,
            new Vector2(
                layout.Destination.X - layout.Source.X * scale.X,
                layout.Destination.Y - layout.Source.Y * scale.Y));
    }

    public Matrix4x4 Matrix =>
        Matrix4x4.CreateScale(Scale.X, Scale.Y, 1f) * Matrix4x4.CreateTranslation(Offset.X, Offset.Y, 0f);

    public Vector2 Apply(Vector2 designPosition) => designPosition * Scale + Offset;
}
