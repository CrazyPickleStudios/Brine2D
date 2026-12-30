using System.Numerics;
using System.Text.Json.Serialization;
using Brine2D.ECS;
using Brine2D.UI;

namespace Brine2D.Systems.Tween;

/// <summary>
/// Moves the entity's <see cref="Brine2D.ECS.Components.TransformComponent.LocalPosition"/> from
/// <see cref="From"/> to <see cref="To"/> over <see cref="Duration"/> seconds.
/// Advanced by <see cref="PositionTweenSystem"/>, which runs in every scene by default, and paused
/// together with the world.
/// </summary>
/// <remarks>
/// For an entity without a parent, local position is world position. Easing functions and loop modes are
/// the same ones the UI tweens use (<see cref="UIEasing"/>, <see cref="UITweenLoopMode"/>).
/// </remarks>
/// <example>
/// <code>
/// entity.AddComponent&lt;PositionTweenComponent&gt;(t =>
/// {
///     t.To = new Vector2(400f, 120f);
///     t.Duration = 0.5f;
///     t.Easing = UIEasing.CubicOut;
///     t.DestroyOnComplete = true;
/// });
/// </code>
/// </example>
public class PositionTweenComponent : Component
{
    private float _duration = 1f;
    private float _elapsed;
    private float _delay;
    private float _remainingDelay;
    private bool _forward = true;
    private Vector2 _start;
    private bool _started;

    /// <summary>
    /// Start position. When <c>null</c>, the tween starts from wherever the entity is on its first update.
    /// </summary>
    public Vector2? From { get; set; }

    /// <summary>End position.</summary>
    public Vector2 To { get; set; }

    /// <summary>Animation length in seconds. Must be greater than zero.</summary>
    public float Duration
    {
        get => _duration;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _duration = value;
        }
    }

    /// <summary>Seconds to wait before the animation begins. Must be non-negative.</summary>
    public float Delay
    {
        get => _delay;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _delay = value;
        }
    }

    /// <summary>Easing function from normalised time [0,1] to normalised progress. Linear when <c>null</c>. Not serialized.</summary>
    [JsonIgnore]
    public Func<float, float>? Easing { get; set; }

    /// <summary>What happens when the tween reaches its end.</summary>
    public UITweenLoopMode LoopMode { get; set; } = UITweenLoopMode.Once;

    /// <summary>Destroys the entity when a <see cref="UITweenLoopMode.Once"/> tween completes.</summary>
    public bool DestroyOnComplete { get; set; }

    /// <summary>Invoked once when a <see cref="UITweenLoopMode.Once"/> tween completes. Not serialized.</summary>
    [JsonIgnore]
    public Action? OnComplete { get; set; }

    /// <summary>Whether the tween has finished. Always false for looping tweens.</summary>
    public bool IsComplete { get; private set; }

    /// <summary>Whether the tween is paused. Paused tweens do not advance.</summary>
    public bool IsPaused { get; set; }

    /// <summary>Normalised progress in [0, 1] before easing, measured in the direction currently travelled.</summary>
    public float Progress => Math.Clamp(_elapsed / _duration, 0f, 1f);

    /// <summary>
    /// Restarts the tween from the beginning, including <see cref="Delay"/>, and re-reads the start position
    /// if <see cref="From"/> is <c>null</c>.
    /// </summary>
    public void Restart()
    {
        _elapsed = 0f;
        _forward = true;
        _started = false;
        IsComplete = false;
    }

    internal bool Advance(float deltaTime, Vector2 current, out Vector2 position)
    {
        position = current;

        if (IsComplete || IsPaused)
            return false;

        if (!_started)
        {
            _start = From ?? current;
            _remainingDelay = _delay;
            _started = true;
        }

        if (_remainingDelay > 0f)
        {
            _remainingDelay -= deltaTime;
            if (_remainingDelay > 0f)
                return false;

            deltaTime = -_remainingDelay;
            _remainingDelay = 0f;
        }

        _elapsed += deltaTime;
        var finished = false;

        while (_elapsed >= _duration)
        {
            if (LoopMode == UITweenLoopMode.Once)
            {
                _elapsed = _duration;
                finished = true;
                break;
            }

            _elapsed -= _duration;
            if (LoopMode == UITweenLoopMode.PingPong)
                _forward = !_forward;
        }

        var t = Math.Clamp(_elapsed / _duration, 0f, 1f);
        if (!_forward)
            t = 1f - t;

        var eased = (Easing ?? UIEasing.Linear)(t);
        position = Vector2.Lerp(_start, To, eased);

        if (finished)
            IsComplete = true;

        return true;
    }
}
