namespace Brine2D.Input;

/// <summary>
/// Which way a gamepad axis is pushed from its center.
/// </summary>
/// <remarks>
/// For a stick, <see cref="Negative"/> is left on an X axis and up on a Y axis, and <see cref="Positive"/> is
/// right on an X axis and down on a Y axis.
/// </remarks>
public enum GamepadAxisDirection
{
    /// <summary>Below zero: left on an X axis, up on a Y axis.</summary>
    Negative,

    /// <summary>Above zero: right on an X axis, down on a Y axis.</summary>
    Positive
}
