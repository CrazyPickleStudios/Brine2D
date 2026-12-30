namespace Brine2D.Input;

/// <summary>
///     The label printed on a gamepad face button. Use it to show button prompts that match the
///     controller in the player's hands. <see cref="GamepadButton" /> names buttons by position, as on
///     an Xbox pad, so <see cref="GamepadButton.A" /> is the bottom button on every controller but is
///     labeled <see cref="B" /> on a Nintendo Switch pad and <see cref="Cross" /> on a PlayStation pad.
/// </summary>
public enum GamepadButtonLabel
{
    /// <summary>
    ///     The button has no printed face label, or the controller is not connected.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     Labeled A.
    /// </summary>
    A,

    /// <summary>
    ///     Labeled B.
    /// </summary>
    B,

    /// <summary>
    ///     Labeled X.
    /// </summary>
    X,

    /// <summary>
    ///     Labeled Y.
    /// </summary>
    Y,

    /// <summary>
    ///     Labeled with a cross, found on PlayStation controllers.
    /// </summary>
    Cross,

    /// <summary>
    ///     Labeled with a circle, found on PlayStation controllers.
    /// </summary>
    Circle,

    /// <summary>
    ///     Labeled with a square, found on PlayStation controllers.
    /// </summary>
    Square,

    /// <summary>
    ///     Labeled with a triangle, found on PlayStation controllers.
    /// </summary>
    Triangle
}
