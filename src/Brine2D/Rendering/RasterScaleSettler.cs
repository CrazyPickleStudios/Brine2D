using System.Numerics;

namespace Brine2D.Rendering;

/// <summary>
/// Chooses the scale at which UI text is rasterized from the output scale of the viewport. The scale is
/// quantized, and while the window is being resized it holds the previous value until the output scale
/// has been steady for <see cref="SettleFrames"/> frames, so that a drag-resize does not rasterize a new
/// set of glyphs on every frame.
/// </summary>
internal sealed class RasterScaleSettler
{
    internal const int SettleFrames = 8;
    internal const float MinScale = 0.25f;
    internal const float MaxScale = 8f;

    private const float Steps = 32f;
    private const float UnityTolerance = 0.02f;

    private bool _hasValue;
    private float _applied = 1f;
    private float _pending = 1f;
    private int _steadyFrames;

    public float Current => _applied;

    /// <summary>
    /// Maps an output scale to the nearest rasterization scale: clamped, rounded to 1/32 steps, and snapped
    /// to exactly 1 when within 2% of it.
    /// </summary>
    public static float Quantize(Vector2 scale)
    {
        float raster = Math.Clamp(Math.Max(scale.X, scale.Y), MinScale, MaxScale);
        raster = MathF.Round(raster * Steps) / Steps;
        return MathF.Abs(raster - 1f) < UnityTolerance ? 1f : raster;
    }

    /// <summary>
    /// Call once per frame with the current output scale and use the returned value for that frame.
    /// The first call adopts the scale immediately.
    /// </summary>
    public float Update(Vector2 scale)
    {
        float target = Quantize(scale);

        if (!_hasValue)
        {
            _hasValue = true;
            _applied = _pending = target;
            _steadyFrames = 0;
            return _applied;
        }

        if (target == _applied)
        {
            _pending = target;
            _steadyFrames = 0;
            return _applied;
        }

        if (target == _pending)
        {
            _steadyFrames++;
        }
        else
        {
            _pending = target;
            _steadyFrames = 1;
        }

        if (_steadyFrames >= SettleFrames)
        {
            _applied = _pending;
            _steadyFrames = 0;
        }

        return _applied;
    }
}
