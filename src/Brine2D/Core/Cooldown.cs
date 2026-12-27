namespace Brine2D.Core;

/// <summary>
/// Limits how often something can happen, such as firing a weapon or using an ability.
/// </summary>
/// <remarks>
/// A cooldown starts ready. Call <see cref="TryUse"/> when the action is requested: it returns true and starts
/// the cooldown if it was ready, otherwise false. Advance it once per frame with <see cref="Update(float)"/>.
/// </remarks>
public sealed class Cooldown
{
    private float _duration;

    /// <summary>
    /// Creates a cooldown that is ready to use.
    /// </summary>
    /// <param name="duration">Seconds the cooldown lasts after each use. Must not be negative.</param>
    public Cooldown(float duration)
    {
        Duration = duration;
    }

    /// <summary>
    /// Seconds the cooldown lasts after each use.
    /// </summary>
    public float Duration
    {
        get => _duration;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _duration = value;
        }
    }

    /// <summary>
    /// Seconds until the cooldown is ready again. Zero when ready.
    /// </summary>
    public float Remaining { get; private set; }

    /// <summary>
    /// Whether the action can be used now.
    /// </summary>
    public bool IsReady => Remaining <= 0f;

    /// <summary>
    /// Fraction of the cooldown that has passed, from 0 just after use to 1 when ready.
    /// Handy for drawing a cooldown bar or radial.
    /// </summary>
    public float Progress => _duration <= 0f ? 1f : Math.Clamp(1f - Remaining / _duration, 0f, 1f);

    /// <summary>
    /// Starts the cooldown if it is ready.
    /// </summary>
    /// <returns>True if the action may proceed; false if the cooldown is still running.</returns>
    public bool TryUse()
    {
        if (!IsReady)
            return false;

        Remaining = _duration;
        return true;
    }

    /// <summary>
    /// Counts the cooldown down.
    /// </summary>
    /// <param name="deltaSeconds">Seconds since the last update.</param>
    public void Update(float deltaSeconds)
    {
        if (Remaining > 0f && deltaSeconds > 0f)
            Remaining = Math.Max(0f, Remaining - deltaSeconds);
    }

    /// <summary>
    /// Counts the cooldown down by the frame's elapsed time.
    /// </summary>
    /// <param name="gameTime">The current frame timing.</param>
    public void Update(GameTime gameTime) => Update((float)gameTime.DeltaTime);

    /// <summary>
    /// Makes the cooldown ready immediately.
    /// </summary>
    public void Reset() => Remaining = 0f;
}
