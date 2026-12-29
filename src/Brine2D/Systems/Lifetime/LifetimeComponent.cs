using Brine2D.ECS;

namespace Brine2D.Systems.Lifetime;

/// <summary>
/// Destroys the owning entity once <see cref="Duration"/> seconds have elapsed.
/// Advanced by <see cref="LifetimeSystem"/>, which runs in every scene by default, and paused
/// together with the world.
/// </summary>
public class LifetimeComponent : Component
{
    private float _duration;
    private float _elapsed;

    /// <summary>
    /// Seconds the entity lives for. Must be non-negative; 0 destroys the entity on the next update.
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
    /// Seconds that have passed since the component was added or last reset.
    /// </summary>
    public float Elapsed
    {
        get => _elapsed;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _elapsed = value;
        }
    }

    /// <summary>
    /// Seconds left before the entity is destroyed.
    /// </summary>
    public float Remaining => Math.Max(0f, _duration - _elapsed);

    /// <summary>
    /// Whether <see cref="Elapsed"/> has reached <see cref="Duration"/>.
    /// </summary>
    public bool IsExpired => _elapsed >= _duration;

    /// <summary>
    /// Restarts the countdown from the full <see cref="Duration"/>.
    /// </summary>
    public void Reset() => _elapsed = 0f;
}
