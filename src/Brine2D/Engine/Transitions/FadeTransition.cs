using Brine2D.Core;
using Brine2D.Rendering;

namespace Brine2D.Engine.Transitions;

/// <summary>
/// A simple fade transition between scenes.
/// The first half fades the outgoing scene to a solid color, the second half fades the color
/// out to reveal the new scene. The outgoing scene stays on screen (frozen) during the first half.
/// The fill extends past the renderer size so letterbox bars are covered too.
/// </summary>
public class FadeTransition : ISceneTransition
{
    private const float Overscan = 65536f;

    private readonly Color _color;
    private float _elapsed;

    public float Duration { get; }
    public bool IsComplete => _elapsed >= Duration;
    public float Progress => Math.Clamp(_elapsed / Duration, 0f, 1f);

    /// <inheritdoc />
    public bool ShowsOutgoingScene => !IsComplete && Progress < 0.5f;

    /// <summary>
    /// Creates a new fade transition.
    /// </summary>
    /// <param name="duration">Duration in seconds (half for fade out, half for fade in).</param>
    /// <param name="color">Color to fade to/from.</param>
    public FadeTransition(float duration = 1f, Color? color = null)
    {
        Duration = duration;
        _color = color ?? Color.Black;
    }

    public void Begin() => _elapsed = 0f;

    public void Update(GameTime gameTime) => _elapsed += (float)gameTime.DeltaTime;

    public void Render(IRenderer renderer)
    {
        if (IsComplete) return;

        float normalizedProgress = Progress;
        byte alpha;

        if (normalizedProgress < 0.5f)
        {
            alpha = (byte)(normalizedProgress * 2f * 255f);
        }
        else
        {
            alpha = (byte)((1f - (normalizedProgress - 0.5f) * 2f) * 255f);
        }

        var fadeColor = new Color(_color.R, _color.G, _color.B, alpha);
        renderer.DrawRectangleFilled(-Overscan, -Overscan, renderer.Width + 2f * Overscan, renderer.Height + 2f * Overscan, fadeColor);
    }
}