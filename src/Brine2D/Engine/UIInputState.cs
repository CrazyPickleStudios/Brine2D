using Brine2D.Input;

namespace Brine2D.Engine;

/// <summary>
/// Reports whether the scene's UI took this frame's input. Reads the <see cref="InputLayerManager"/> when
/// one is registered, otherwise the results of the canvas processed directly by the scene manager.
/// </summary>
internal sealed class UIInputState
{
    private InputLayerManager? _layers;
    private bool _keyboard;
    private bool _mouse;
    private bool _gamepad;

    internal bool KeyboardConsumed => _layers?.KeyboardConsumed ?? _keyboard;

    internal bool MouseConsumed => _layers?.MouseConsumed ?? _mouse;

    internal bool GamepadConsumed => _layers?.GamepadConsumed ?? _gamepad;

    internal void UseLayers(InputLayerManager? layers)
    {
        _layers = layers;
        Reset();
    }

    internal void Record(bool keyboard, bool mouse, bool gamepad)
    {
        _keyboard = keyboard;
        _mouse = mouse;
        _gamepad = gamepad;
    }

    internal void Reset() => Record(false, false, false);
}
