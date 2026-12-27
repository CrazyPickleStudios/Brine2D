namespace Brine2D.Core;

/// <summary>
/// A countdown timer that you advance from your update loop. Use it for one-shot delays
/// ("respawn in 2 seconds") or repeating intervals ("spawn an enemy every 0.5 seconds").
/// </summary>
/// <remarks>
/// The timer does not run on its own. Call <see cref="Update(float)"/> or <see cref="Update(GameTime)"/>
/// once per frame; because it only advances when you update it, it pauses naturally with the world.
/// </remarks>
public sealed class GameTimer
{
    private float _duration;

    /// <summary>
    /// Creates a timer that starts running immediately.
    /// </summary>
    /// <param name="duration">Length of one cycle in seconds. Must be greater than zero.</param>
    /// <param name="repeating">When true the timer restarts after each cycle instead of finishing.</param>
    public GameTimer(float duration, bool repeating = false)
    {
        Duration = duration;
        Repeating = repeating;
        IsRunning = true;
    }

    /// <summary>
    /// Length of one cycle in seconds.
    /// </summary>
    public float Duration
    {
        get => _duration;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, 0f);
            _duration = value;
        }
    }

    /// <summary>
    /// Seconds elapsed in the current cycle.
    /// </summary>
    public float Elapsed { get; private set; }

    /// <summary>
    /// Whether the timer restarts after each cycle.
    /// </summary>
    public bool Repeating { get; set; }

    /// <summary>
    /// Whether <see cref="Update(float)"/> currently advances the timer.
    /// A one-shot timer stops running once it finishes.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// True once a one-shot timer has completed. Always false for repeating timers.
    /// </summary>
    public bool IsFinished { get; private set; }

    /// <summary>
    /// Seconds left in the current cycle.
    /// </summary>
    public float Remaining => Math.Max(0f, _duration - Elapsed);

    /// <summary>
    /// Progress through the current cycle in the range [0, 1].
    /// </summary>
    public float Progress => Math.Clamp(Elapsed / _duration, 0f, 1f);

    /// <summary>
    /// Advances the timer.
    /// </summary>
    /// <param name="deltaSeconds">Seconds since the last update.</param>
    /// <returns>
    /// How many times the timer completed a cycle during this update. A one-shot timer returns 0 or 1.
    /// A repeating timer can return more than 1 after a long frame, so no ticks are lost.
    /// </returns>
    public int Update(float deltaSeconds)
    {
        if (!IsRunning || deltaSeconds <= 0f)
            return 0;

        Elapsed += deltaSeconds;
        if (Elapsed < _duration)
            return 0;

        if (!Repeating)
        {
            Elapsed = _duration;
            IsRunning = false;
            IsFinished = true;
            return 1;
        }

        var completed = (int)(Elapsed / _duration);
        Elapsed -= completed * _duration;
        return completed;
    }

    /// <summary>
    /// Advances the timer by the frame's elapsed time.
    /// </summary>
    /// <param name="gameTime">The current frame timing.</param>
    /// <returns>See <see cref="Update(float)"/>.</returns>
    public int Update(GameTime gameTime) => Update((float)gameTime.DeltaTime);

    /// <summary>
    /// Stops advancing the timer without resetting it. Call <see cref="Resume"/> to continue.
    /// </summary>
    public void Pause() => IsRunning = false;

    /// <summary>
    /// Continues a paused timer. Has no effect on a finished one-shot timer; use <see cref="Restart"/> for that.
    /// </summary>
    public void Resume()
    {
        if (!IsFinished)
            IsRunning = true;
    }

    /// <summary>
    /// Resets the timer to the start of a cycle and runs it.
    /// </summary>
    public void Restart()
    {
        Elapsed = 0f;
        IsFinished = false;
        IsRunning = true;
    }

    /// <summary>
    /// Resets the timer to the start of a cycle and restarts it with a new duration.
    /// </summary>
    /// <param name="duration">New cycle length in seconds.</param>
    public void Restart(float duration)
    {
        Duration = duration;
        Restart();
    }
}
