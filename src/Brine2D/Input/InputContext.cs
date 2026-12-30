using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text;
using Brine2D.Common;
using Brine2D.Core;
using Brine2D.Events;
using Brine2D.Rendering;
using Microsoft.Extensions.Logging;

namespace Brine2D.Input;

/// <summary>
/// SDL3 implementation of the input context.
/// Subscribes to internal SDL events and maintains per-frame input state.
/// Publishes high-level, framework-agnostic events for user code.
/// </summary>
/// <remarks>
/// Thread-safe: all mutable state is guarded by <see cref="_stateLock"/>.
/// The lock is never held while publishing events to avoid deadlocks when
/// user handlers query input state re-entrantly.
/// </remarks>
internal sealed class InputContext : IInputContext, IDisposable
{
    private static readonly GamepadAxis[] AllAxes =
    [
        GamepadAxis.LeftX, GamepadAxis.LeftY,
        GamepadAxis.RightX, GamepadAxis.RightY,
        GamepadAxis.LeftTrigger, GamepadAxis.RightTrigger,
    ];

    private readonly ILogger<InputContext> _logger;
    private readonly IEventBus _publicEventBus;
    private readonly IEventBus _internalEventBus;
    private readonly ISDL3WindowProvider? _windowProvider;
    private readonly IViewport? _viewport;
    private volatile bool _relativeMouseMode;
    private readonly Lock _stateLock = new();
    private readonly List<IDisposable> _subscriptions = [];

    private readonly HashSet<Key> _keysDown           = new();
    private readonly HashSet<Key> _keysPressed        = new();
    private readonly HashSet<Key> _keysReleased       = new();

    private Vector2 _mousePosition;
    private Vector2 _mouseDelta;
    private float   _scrollWheelDelta;
    private float   _scrollWheelDeltaX;
    private readonly HashSet<MouseButton> _mouseButtonsDown     = new();
    private readonly HashSet<MouseButton> _mouseButtonsPressed  = new();
    private readonly HashSet<MouseButton> _mouseButtonsReleased = new();

    private readonly Dictionary<uint, nint>               _gamepads              = new();
    private readonly List<uint?>                           _gamepadSlots          = [];
    private readonly Dictionary<uint, HashSet<GamepadButton>> _gamepadButtonsDown     = new();
    private readonly Dictionary<uint, HashSet<GamepadButton>> _gamepadButtonsPressed  = new();
    private readonly Dictionary<uint, HashSet<GamepadButton>> _gamepadButtonsReleased = new();

    private readonly Dictionary<(uint DeviceId, GamepadAxis Axis), bool> _previousAxisActive = new();
    private readonly Dictionary<(uint DeviceId, GamepadAxis Axis), bool> _currentAxisActive = new();
    private readonly Dictionary<(uint DeviceId, GamepadAxis Axis), int> _previousAxisDirection = new();
    private readonly Dictionary<(uint DeviceId, GamepadAxis Axis), int> _currentAxisDirection = new();

    private bool            _textInputActive;
    private (int X, int Y, int W, int H, int Cursor)? _textInputArea;
    private readonly StringBuilder _textInputBuffer        = new();
    private string          _imeComposition = string.Empty;
    private int             _imeCompositionCursor;
    private bool            _backspacePressedThisFrame;
    private bool            _returnPressedThisFrame;
    private bool            _deletePressedThisFrame;

    private float _gamepadDeadzone = 0.2f;
    private float _gamepadPressThreshold = 0.5f;
    
    public Vector2 MousePosition => ToDesign(WindowMousePosition);

    public Vector2 WindowMousePosition { get { lock (_stateLock) return _mousePosition; } }

    public bool IsMouseInViewport => _viewport == null || _viewport.TryWindowToDesign(WindowMousePosition, out _);

    public Vector2 MouseDelta
    {
        get
        {
            Vector2 raw;
            lock (_stateLock)
                raw = _mouseDelta;

            return ToDesignDelta(raw);
        }
    }
    public float ScrollWheelDelta { get { lock (_stateLock) return _scrollWheelDelta; } }
    public float ScrollWheelDeltaX { get { lock (_stateLock) return _scrollWheelDeltaX; } }
    public bool IsTextInputActive { get { lock (_stateLock) return _textInputActive; } }
    public string ImeComposition { get { lock (_stateLock) return _imeComposition; } }
    public int ImeCompositionCursor { get { lock (_stateLock) return _imeCompositionCursor; } }

    public float GamepadDeadzone
    {
        get { lock (_stateLock) return _gamepadDeadzone; }
        set { lock (_stateLock) _gamepadDeadzone = Math.Clamp(value, 0f, 1f); }
    }

    public float GamepadPressThreshold
    {
        get { lock (_stateLock) return _gamepadPressThreshold; }
        set { lock (_stateLock) _gamepadPressThreshold = Math.Clamp(value, 0f, 1f); }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 cursor subsystem.")]
    public bool IsCursorVisible
    {
        get => SDL3.SDL.CursorVisible();
        set
        {
            if (value)
                SDL3.SDL.ShowCursor();
            else
                SDL3.SDL.HideCursor();
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 mouse subsystem.")]
    public bool IsRelativeMouseMode
    {
        get => SDL3.SDL.GetWindowRelativeMouseMode(_windowProvider?.Window ?? IntPtr.Zero);
        set
        {
            _relativeMouseMode = value;
            SDL3.SDL.SetWindowRelativeMouseMode(_windowProvider?.Window ?? IntPtr.Zero, value);
        }
    }

    public InputContext(
        ILogger<InputContext> logger,
        IEventBus publicEventBus,
        IEventBus internalEventBus,
        ISDL3WindowProvider? windowProvider = null,
        IViewport? viewport = null)
    {
        _logger           = logger           ?? throw new ArgumentNullException(nameof(logger));
        _publicEventBus   = publicEventBus   ?? throw new ArgumentNullException(nameof(publicEventBus));
        _internalEventBus = internalEventBus ?? throw new ArgumentNullException(nameof(internalEventBus));
        _windowProvider   = windowProvider;
        _viewport         = viewport;

        SubscribeToInternalEvents();
        EnumerateGamepads();
        InitializeMousePosition();
    }

    void IInputContext.Update()
    {
        SnapshotAxisState();
        ClearPerFrameBuffers();
    }

    /// <summary>
    /// Promotes the previous frame's current axis state to the previous buffer, then
    /// captures a fresh snapshot of live axis values into the current buffer.
    /// Called at frame start so that <see cref="IsGamepadAxisPressed"/> and
    /// <see cref="IsGamepadAxisReleased"/> can compare last frame's state against
    /// this frame's live values.
    /// </summary>
    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    private void SnapshotAxisState()
    {
        lock (_stateLock)
        {
            var deadzone = _gamepadDeadzone;
            var pressThreshold = Math.Max(_gamepadDeadzone, _gamepadPressThreshold);

            _previousAxisActive.Clear();
            foreach (var kvp in _currentAxisActive)
                _previousAxisActive[kvp.Key] = kvp.Value;
            _currentAxisActive.Clear();

            _previousAxisDirection.Clear();
            foreach (var kvp in _currentAxisDirection)
                _previousAxisDirection[kvp.Key] = kvp.Value;
            _currentAxisDirection.Clear();

            for (int g = 0; g < _gamepadSlots.Count; g++)
            {
                var slot = _gamepadSlots[g];
                if (slot == null)
                    continue;

                var deviceId = slot.Value;
                if (!_gamepads.TryGetValue(deviceId, out var gamepad))
                    continue;

                for (int a = 0; a < AllAxes.Length; a++)
                {
                    var axis = AllAxes[a];
                    var raw = SDL3.SDL.GetGamepadAxis(gamepad, InputMapping.ToSDLAxis(axis));
                    var value = Math.Clamp(raw / 32767f, -1f, 1f);
                    var isActive = axis is GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger
                        ? value > deadzone
                        : MathF.Abs(value) > pressThreshold;

                    _currentAxisActive[(deviceId, axis)] = isActive;
                    _currentAxisDirection[(deviceId, axis)] = AxisDirectionOf(value, pressThreshold);
                }
            }
        }
    }

    /// <summary>
    /// Clears all per-frame input state.
    /// Called directly by unit tests to simulate a new frame boundary.
    /// </summary>
    internal void ClearFrameState() => ClearPerFrameBuffers();

    private void ClearPerFrameBuffers()
    {
        lock (_stateLock)
        {
            _keysPressed.Clear();
            _keysReleased.Clear();
            _mouseButtonsPressed.Clear();
            _mouseButtonsReleased.Clear();
            _mouseDelta = Vector2.Zero;
            _scrollWheelDelta = 0f;
            _scrollWheelDeltaX = 0f;
            _textInputBuffer.Clear();
            _backspacePressedThisFrame = false;
            _returnPressedThisFrame = false;
            _deletePressedThisFrame = false;

            foreach (var set in _gamepadButtonsPressed.Values)
                set.Clear();
            foreach (var set in _gamepadButtonsReleased.Values)
                set.Clear();
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 mouse device.")]
    private void InitializeMousePosition()
    {
        SDL3.SDL.GetMouseState(out float mx, out float my);
        _mousePosition = new Vector2(mx, my);
    }

    private Vector2 ToDesign(Vector2 windowPosition) =>
        _viewport?.WindowToDesign(windowPosition) ?? windowPosition;

    private Vector2 ToDesignDelta(Vector2 windowDelta) =>
        _viewport == null || _relativeMouseMode ? windowDelta : _viewport.WindowToDesignDelta(windowDelta);

    private void SubscribeToInternalEvents()
    {
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3KeyDownEvent>(OnKeyDown));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3KeyUpEvent>(OnKeyUp));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3MouseButtonDownEvent>(OnMouseButtonDown));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3MouseButtonUpEvent>(OnMouseButtonUp));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3MouseWheelEvent>(OnMouseWheel));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3MouseMotionEvent>(OnMouseMotion));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3TextInputEvent>(OnTextInput));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3TextEditingEvent>(OnTextEditing));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3GamepadButtonDownEvent>(OnGamepadButtonDown));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3GamepadButtonUpEvent>(OnGamepadButtonUp));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3GamepadAddedEvent>(OnGamepadAdded));
        _subscriptions.Add(_internalEventBus.Subscribe<SDL3GamepadRemovedEvent>(OnGamepadRemoved));
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad subsystem.")]
    private void EnumerateGamepads()
    {
        var gamepadIds = SDL3.SDL.GetGamepads(out int numGamepads);

        if (gamepadIds != null && numGamepads > 0)
        {
            _logger.LogInformation("Found {Count} gamepad(s)", numGamepads);

            for (int i = 0; i < numGamepads; i++)
            {
                var deviceId = gamepadIds[i];
                var gamepad  = SDL3.SDL.OpenGamepad(deviceId);

                if (gamepad != IntPtr.Zero)
                {
                    lock (_stateLock)
                    {
                        _gamepads[deviceId] = gamepad;
                        _gamepadSlots.Add(deviceId);
                        _gamepadButtonsDown[deviceId]     = new HashSet<GamepadButton>();
                        _gamepadButtonsPressed[deviceId]  = new HashSet<GamepadButton>();
                        _gamepadButtonsReleased[deviceId] = new HashSet<GamepadButton>();
                    }

                    _logger.LogInformation("Gamepad {DeviceId} opened: {Name}",
                        deviceId, SDL3.SDL.GetGamepadName(gamepad));
                }
                else
                {
                    _logger.LogWarning("Failed to open gamepad {DeviceId}", deviceId);
                }
            }
        }
        else
        {
            _logger.LogInformation("No gamepads found");
        }
    }

    private void OnKeyDown(SDL3KeyDownEvent evt)
    {
        var key = InputMapping.ToKey(evt.KeyEvent.Key);
        if (key == Key.Unknown) return;

        bool isRepeat = evt.KeyEvent.Repeat;

        lock (_stateLock)
        {
            _keysDown.Add(key);

            if (!isRepeat)
                _keysPressed.Add(key);

            if (key == Key.Backspace) _backspacePressedThisFrame = true;
            if (key == Key.Enter)     _returnPressedThisFrame    = true;
            if (key == Key.Delete)    _deletePressedThisFrame    = true;
        }

        _publicEventBus.Publish(new KeyPressedEvent(key, IsRepeat: isRepeat));
    }

    private void OnKeyUp(SDL3KeyUpEvent evt)
    {
        var key = InputMapping.ToKey(evt.KeyEvent.Key);
        if (key == Key.Unknown) return;

        lock (_stateLock)
        {
            _keysDown.Remove(key);
            _keysReleased.Add(key);
        }

        _publicEventBus.Publish(new KeyReleasedEvent(key));
    }

    private void OnMouseButtonDown(SDL3MouseButtonDownEvent evt)
    {
        var button = InputMapping.ToMouseButton(evt.ButtonEvent.Button);
        if (button == MouseButton.Unknown) return;

        Vector2 position;
        lock (_stateLock)
        {
            _mouseButtonsDown.Add(button);
            _mouseButtonsPressed.Add(button);
            position = _mousePosition;
        }

        _publicEventBus.Publish(new MouseButtonPressedEvent(button, ToDesign(position)));
    }

    private void OnMouseButtonUp(SDL3MouseButtonUpEvent evt)
    {
        var button = InputMapping.ToMouseButton(evt.ButtonEvent.Button);
        if (button == MouseButton.Unknown) return;

        Vector2 position;
        lock (_stateLock)
        {
            _mouseButtonsDown.Remove(button);
            _mouseButtonsReleased.Add(button);
            position = _mousePosition;
        }

        _publicEventBus.Publish(new MouseButtonReleasedEvent(button, ToDesign(position)));
    }

    private void OnMouseWheel(SDL3MouseWheelEvent evt)
    {
        lock (_stateLock)
        {
            _scrollWheelDelta  += evt.WheelEvent.Y;
            _scrollWheelDeltaX += evt.WheelEvent.X;
        }

        _publicEventBus.Publish(new MouseScrolledEvent(evt.WheelEvent.X, evt.WheelEvent.Y));
    }

    private void OnMouseMotion(SDL3MouseMotionEvent evt)
    {
        Vector2 position;
        Vector2 delta = new(evt.MotionEvent.XRel, evt.MotionEvent.YRel);

        lock (_stateLock)
        {
            _mousePosition = new Vector2(evt.MotionEvent.X, evt.MotionEvent.Y);
            _mouseDelta   += delta;
            position       = _mousePosition;
        }

        _publicEventBus.Publish(new MouseMovedEvent(ToDesign(position), ToDesignDelta(delta)));
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 text input and PointerToString.")]
    private void OnTextInput(SDL3TextInputEvent evt)
    {
        var text = SDL3.SDL.PointerToString(evt.TextEvent.Text);

        if (!string.IsNullOrEmpty(text))
        {
            lock (_stateLock)
            {
                if (_textInputActive)
                {
                    _textInputBuffer.Append(text);
                }

                ClearImeComposition();
            }

            _logger.LogTrace("Text input: {Text}", text);
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 text editing and PointerToString.")]
    private void OnTextEditing(SDL3TextEditingEvent evt)
    {
        var text = SDL3.SDL.PointerToString(evt.EditEvent.Text) ?? string.Empty;
        SetImeComposition(text, evt.EditEvent.Start);
    }

    /// <summary>
    /// Stores the current IME composition. <paramref name="cursorInCharacters"/> counts Unicode characters
    /// (as SDL reports it) and is converted to a UTF-16 index; a negative value places the caret at the end.
    /// </summary>
    internal void SetImeComposition(string text, int cursorInCharacters)
    {
        lock (_stateLock)
        {
            if (!_textInputActive)
            {
                ClearImeComposition();
                return;
            }

            _imeComposition = text;
            _imeCompositionCursor = ToUtf16Index(text, cursorInCharacters);
        }
    }

    private void ClearImeComposition()
    {
        _imeComposition = string.Empty;
        _imeCompositionCursor = 0;
    }

    private static int ToUtf16Index(string text, int characters)
    {
        if (characters < 0)
            return text.Length;

        int index = 0;
        for (int i = 0; i < characters && index < text.Length; i++)
            index += char.IsHighSurrogate(text[index]) && index + 1 < text.Length ? 2 : 1;

        return index;
    }

    private void OnGamepadButtonDown(SDL3GamepadButtonDownEvent evt)
    {
        var deviceId = evt.ButtonEvent.Which;
        var button   = InputMapping.ToGamepadButton((SDL3.SDL.GamepadButton)evt.ButtonEvent.Button);

        if (button == GamepadButton.Unknown) return;

        int gamepadIndex;
        lock (_stateLock)
        {
            if (!_gamepadButtonsDown.ContainsKey(deviceId))
            {
                _logger.LogWarning("Received button event for unknown gamepad device {DeviceId}", deviceId);
                return;
            }

            _gamepadButtonsDown[deviceId].Add(button);
            _gamepadButtonsPressed[deviceId].Add(button);
            gamepadIndex = IndexOfDevice(deviceId);
        }

        _publicEventBus.Publish(new GamepadButtonPressedEvent(button, gamepadIndex));
        _logger.LogTrace("Gamepad {DeviceId} button {Button} pressed", deviceId, button);
    }

    private void OnGamepadButtonUp(SDL3GamepadButtonUpEvent evt)
    {
        var deviceId = evt.ButtonEvent.Which;
        var button   = InputMapping.ToGamepadButton((SDL3.SDL.GamepadButton)evt.ButtonEvent.Button);

        if (button == GamepadButton.Unknown) return;

        int gamepadIndex;
        lock (_stateLock)
        {
            if (!_gamepadButtonsDown.ContainsKey(deviceId)) return;

            _gamepadButtonsDown[deviceId].Remove(button);
            _gamepadButtonsReleased[deviceId].Add(button);
            gamepadIndex = IndexOfDevice(deviceId);
        }

        _publicEventBus.Publish(new GamepadButtonReleasedEvent(button, gamepadIndex));
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad subsystem.")]
    private void OnGamepadAdded(SDL3GamepadAddedEvent evt)
    {
        var deviceId = evt.DeviceEvent.Which;

        // Controllers present at startup are opened by EnumerateGamepads, and SDL also queues an
        // added event for each of them, so skip a device that is already registered.
        lock (_stateLock)
        {
            if (_gamepads.ContainsKey(deviceId))
                return;
        }

        var gamepad = SDL3.SDL.OpenGamepad(deviceId);

        if (gamepad != IntPtr.Zero)
        {
            int gamepadIndex;
            lock (_stateLock)
            {
                _gamepads[deviceId] = gamepad;
                gamepadIndex = AllocateSlot(deviceId);
                _gamepadButtonsDown[deviceId]     = new HashSet<GamepadButton>();
                _gamepadButtonsPressed[deviceId]  = new HashSet<GamepadButton>();
                _gamepadButtonsReleased[deviceId] = new HashSet<GamepadButton>();
            }

            var name = SDL3.SDL.GetGamepadName(gamepad);
            _logger.LogInformation("Gamepad {DeviceId} connected at slot {Index}: {Name}", deviceId, gamepadIndex, name);
            _publicEventBus.Publish(new GamepadConnectedEvent(gamepadIndex, name ?? "Unknown"));
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad subsystem.")]
    private void OnGamepadRemoved(SDL3GamepadRemovedEvent evt)
    {
        var deviceId = evt.DeviceEvent.Which;

        nint gamepad;
        int gamepadIndex;
        lock (_stateLock)
        {
            if (!_gamepads.TryGetValue(deviceId, out gamepad))
                return;

            gamepadIndex = IndexOfDevice(deviceId);
            if (gamepadIndex >= 0)
                _gamepadSlots[gamepadIndex] = null;

            _gamepads.Remove(deviceId);
            _gamepadButtonsDown.Remove(deviceId);
            _gamepadButtonsPressed.Remove(deviceId);
            _gamepadButtonsReleased.Remove(deviceId);

            foreach (var axis in AllAxes)
            {
                _previousAxisActive.Remove((deviceId, axis));
                _currentAxisActive.Remove((deviceId, axis));
                _previousAxisDirection.Remove((deviceId, axis));
                _currentAxisDirection.Remove((deviceId, axis));
            }
        }

        SDL3.SDL.CloseGamepad(gamepad);
        _logger.LogInformation("Gamepad {DeviceId} disconnected from slot {Index}", deviceId, gamepadIndex);
        _publicEventBus.Publish(new GamepadDisconnectedEvent(gamepadIndex));
    }

    public bool IsKeyDown(Key key)     { lock (_stateLock) return _keysDown.Contains(key); }
    public bool IsKeyPressed(Key key)  { lock (_stateLock) return _keysPressed.Contains(key); }
    public bool IsKeyReleased(Key key) { lock (_stateLock) return _keysReleased.Contains(key); }
    public bool IsAnyKeyPressed()      { lock (_stateLock) return _keysPressed.Count > 0; }

    public bool IsMouseButtonDown(MouseButton button)     { lock (_stateLock) return _mouseButtonsDown.Contains(button); }
    public bool IsMouseButtonPressed(MouseButton button)  { lock (_stateLock) return _mouseButtonsPressed.Contains(button); }
    public bool IsMouseButtonReleased(MouseButton button) { lock (_stateLock) return _mouseButtonsReleased.Contains(button); }
    public bool IsAnyMouseButtonPressed()                 { lock (_stateLock) return _mouseButtonsPressed.Count > 0; }

    public bool IsGamepadConnected(int gamepadIndex = 0)
    {
        lock (_stateLock)
            return gamepadIndex >= 0
                && gamepadIndex < _gamepadSlots.Count
                && _gamepadSlots[gamepadIndex] != null;
    }

    public bool IsGamepadButtonDown(GamepadButton button, int gamepadIndex = 0)
    {
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            return deviceId != null
                && _gamepadButtonsDown.TryGetValue(deviceId.Value, out var buttons)
                && buttons.Contains(button);
        }
    }

    public bool IsGamepadButtonPressed(GamepadButton button, int gamepadIndex = 0)
    {
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            return deviceId != null
                && _gamepadButtonsPressed.TryGetValue(deviceId.Value, out var buttons)
                && buttons.Contains(button);
        }
    }

    public bool IsGamepadButtonReleased(GamepadButton button, int gamepadIndex = 0)
    {
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            return deviceId != null
                && _gamepadButtonsReleased.TryGetValue(deviceId.Value, out var buttons)
                && buttons.Contains(button);
        }
    }

    public bool IsAnyGamepadButtonPressed(int gamepadIndex = 0)
    {
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            return deviceId != null
                && _gamepadButtonsPressed.TryGetValue(deviceId.Value, out var buttons)
                && buttons.Count > 0;
        }
    }

    public int ConnectedGamepadCount
    {
        get
        {
            lock (_stateLock)
            {
                int count = 0;
                for (int i = 0; i < _gamepadSlots.Count; i++)
                {
                    if (_gamepadSlots[i] != null)
                        count++;
                }
                return count;
            }
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad subsystem.")]
    public GamepadButtonLabel GetGamepadButtonLabel(GamepadButton button, int gamepadIndex = 0)
    {
        nint gamepad;
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return GamepadButtonLabel.Unknown;
            if (!_gamepads.TryGetValue(deviceId.Value, out gamepad)) return GamepadButtonLabel.Unknown;
        }

        var sdlButton = InputMapping.ToSDLGamepadButton(button);
        if (sdlButton == SDL3.SDL.GamepadButton.Invalid)
            return GamepadButtonLabel.Unknown;

        return InputMapping.ToGamepadButtonLabel(SDL3.SDL.GetGamepadButtonLabel(gamepad, sdlButton));
    }

    public bool IsAnyGamepadButtonPressedOnAny(out int gamepadIndex)
    {
        lock (_stateLock)
        {
            for (int i = 0; i < _gamepadSlots.Count; i++)
            {
                var slot = _gamepadSlots[i];
                if (slot == null)
                    continue;

                if (_gamepadButtonsPressed.TryGetValue(slot.Value, out var buttons) && buttons.Count > 0)
                {
                    gamepadIndex = i;
                    return true;
                }
            }
        }

        gamepadIndex = -1;
        return false;
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public float GetGamepadAxis(GamepadAxis axis, int gamepadIndex = 0)
    {
        nint gamepad;
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return 0f;
            if (!_gamepads.TryGetValue(deviceId.Value, out gamepad)) return 0f;
        }

        var value = SDL3.SDL.GetGamepadAxis(gamepad, InputMapping.ToSDLAxis(axis));
        return Math.Clamp(value / 32767f, -1f, 1f);
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public bool IsGamepadAxisPressed(GamepadAxis axis, int gamepadIndex = 0)
    {
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return false;

            var isActive = _currentAxisActive.TryGetValue((deviceId.Value, axis), out var cur) && cur;
            var wasPreviouslyActive = _previousAxisActive.TryGetValue((deviceId.Value, axis), out var prev) && prev;
            return isActive && !wasPreviouslyActive;
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public bool IsGamepadAxisReleased(GamepadAxis axis, int gamepadIndex = 0)
    {
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return false;

            var isActive = _currentAxisActive.TryGetValue((deviceId.Value, axis), out var cur) && cur;
            var wasPreviouslyActive = _previousAxisActive.TryGetValue((deviceId.Value, axis), out var prev) && prev;
            return !isActive && wasPreviouslyActive;
        }
    }

    /// <summary>
    /// Returns -1 when <paramref name="value"/> is pushed past <paramref name="deadzone"/> in the negative
    /// direction, 1 for the positive direction, and 0 inside the deadzone.
    /// </summary>
    internal static int AxisDirectionOf(float value, float deadzone)
    {
        if (value > deadzone) return 1;
        if (value < -deadzone) return -1;
        return 0;
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public bool IsGamepadAxisDirectionPressed(GamepadAxis axis, GamepadAxisDirection direction, int gamepadIndex = 0)
    {
        var sign = direction == GamepadAxisDirection.Positive ? 1 : -1;
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return false;

            var key = (deviceId.Value, axis);
            var now = _currentAxisDirection.TryGetValue(key, out var cur) ? cur : 0;
            var before = _previousAxisDirection.TryGetValue(key, out var prev) ? prev : 0;
            return now == sign && before != sign;
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public bool IsGamepadAxisDirectionReleased(GamepadAxis axis, GamepadAxisDirection direction, int gamepadIndex = 0)
    {
        var sign = direction == GamepadAxisDirection.Positive ? 1 : -1;
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return false;

            var key = (deviceId.Value, axis);
            var now = _currentAxisDirection.TryGetValue(key, out var cur) ? cur : 0;
            var before = _previousAxisDirection.TryGetValue(key, out var prev) ? prev : 0;
            return before == sign && now != sign;
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public float GetGamepadTrigger(GamepadAxis trigger, int gamepadIndex = 0)
    {
        if (trigger is not (GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger))
            throw new ArgumentException("Only LeftTrigger and RightTrigger are valid.", nameof(trigger));

        return Math.Clamp(GetGamepadAxis(trigger, gamepadIndex), 0f, 1f);
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public bool IsGamepadTriggerPressed(GamepadAxis trigger, int gamepadIndex = 0)
    {
        if (trigger is not (GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger))
            throw new ArgumentException("Only LeftTrigger and RightTrigger are valid.", nameof(trigger));

        return IsGamepadAxisPressed(trigger, gamepadIndex);
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad axis polling.")]
    public bool IsGamepadTriggerReleased(GamepadAxis trigger, int gamepadIndex = 0)
    {
        if (trigger is not (GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger))
            throw new ArgumentException("Only LeftTrigger and RightTrigger are valid.", nameof(trigger));

        return IsGamepadAxisReleased(trigger, gamepadIndex);
    }

    public Vector2 GetGamepadLeftStick(int gamepadIndex = 0) =>
        ApplyRadialDeadzone(new Vector2(
            GetGamepadAxis(GamepadAxis.LeftX, gamepadIndex),
            GetGamepadAxis(GamepadAxis.LeftY, gamepadIndex)));

    public Vector2 GetGamepadRightStick(int gamepadIndex = 0) =>
        ApplyRadialDeadzone(new Vector2(
            GetGamepadAxis(GamepadAxis.RightX, gamepadIndex),
            GetGamepadAxis(GamepadAxis.RightY, gamepadIndex)));

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad rumble subsystem.")]
    public bool RumbleGamepad(float lowFrequency, float highFrequency, TimeSpan duration, int gamepadIndex = 0)
    {
        nint gamepad;
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return false;
            if (!_gamepads.TryGetValue(deviceId.Value, out gamepad)) return false;
        }

        var lowU16 = (ushort)(Math.Clamp(lowFrequency, 0f, 1f) * 0xFFFF);
        var highU16 = (ushort)(Math.Clamp(highFrequency, 0f, 1f) * 0xFFFF);
        var durationMs = (uint)Math.Clamp(duration.TotalMilliseconds, 0, uint.MaxValue);
        return SDL3.SDL.RumbleGamepad(gamepad, lowU16, highU16, durationMs);
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad rumble subsystem.")]
    public bool RumbleGamepadTriggers(float leftTrigger, float rightTrigger, TimeSpan duration, int gamepadIndex = 0)
    {
        nint gamepad;
        lock (_stateLock)
        {
            var deviceId = GetDeviceIdByIndex(gamepadIndex);
            if (deviceId == null) return false;
            if (!_gamepads.TryGetValue(deviceId.Value, out gamepad)) return false;
        }

        var leftU16 = (ushort)(Math.Clamp(leftTrigger, 0f, 1f) * 0xFFFF);
        var rightU16 = (ushort)(Math.Clamp(rightTrigger, 0f, 1f) * 0xFFFF);
        var durationMs = (uint)Math.Clamp(duration.TotalMilliseconds, 0, uint.MaxValue);
        return SDL3.SDL.RumbleGamepadTriggers(gamepad, leftU16, rightU16, durationMs);
    }

    private Vector2 ApplyRadialDeadzone(Vector2 stick)
    {
        float deadzone;
        lock (_stateLock) deadzone = _gamepadDeadzone;

        var magnitude = stick.Length();
        if (magnitude < deadzone)
            return Vector2.Zero;

        var direction = stick / magnitude;
        var rescaled = (magnitude - deadzone) / (1f - deadzone);
        return direction * Math.Min(rescaled, 1f);
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 text input subsystem.")]
    public void StartTextInput()
    {
        lock (_stateLock)
        {
            if (_textInputActive) return;
            _textInputActive = true;
            _textInputArea = null;
            ClearImeComposition();
        }

        SDL3.SDL.StartTextInput(_windowProvider?.Window ?? IntPtr.Zero);
        _logger.LogDebug("Text input started");
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 text input subsystem.")]
    public void StopTextInput()
    {
        lock (_stateLock)
        {
            if (!_textInputActive) return;
            _textInputActive = false;
            ClearImeComposition();
        }

        SDL3.SDL.StopTextInput(_windowProvider?.Window ?? IntPtr.Zero);
        _logger.LogDebug("Text input stopped");
    }

    public string GetTextInput()     { lock (_stateLock) return _textInputBuffer.ToString(); }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 text input subsystem.")]
    public void SetTextInputArea(Rectangle area, float cursorOffsetX)
    {
        var window = _windowProvider?.Window ?? IntPtr.Zero;
        if (window == IntPtr.Zero) return;

        if (_viewport is { IsFixedResolution: true })
        {
            var topLeft = _viewport.DesignToWindow(new Vector2(area.X, area.Y));
            var bottomRight = _viewport.DesignToWindow(new Vector2(area.X + area.Width, area.Y + area.Height));
            var origin = _viewport.DesignToWindow(Vector2.Zero);
            var cursor = _viewport.DesignToWindow(new Vector2(cursorOffsetX, 0f));

            area = new Rectangle(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
            cursorOffsetX = cursor.X - origin.X;
        }

        var key = (
            (int)MathF.Round(area.X),
            (int)MathF.Round(area.Y),
            (int)MathF.Round(area.Width),
            (int)MathF.Round(area.Height),
            (int)MathF.Round(cursorOffsetX));

        lock (_stateLock)
        {
            if (!_textInputActive || _textInputArea == key) return;
            _textInputArea = key;
        }

        var rect = new SDL3.SDL.Rect { X = key.Item1, Y = key.Item2, W = key.Item3, H = key.Item4 };
        SDL3.SDL.SetTextInputArea(window, ref rect, key.Item5);
    }
    public bool IsBackspacePressed() { lock (_stateLock) return _backspacePressedThisFrame; }
    public bool IsReturnPressed()    { lock (_stateLock) return _returnPressedThisFrame; }
    public bool IsDeletePressed()    { lock (_stateLock) return _deletePressedThisFrame; }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 clipboard subsystem.")]
    public string GetClipboardText() => SDL3.SDL.GetClipboardText() ?? string.Empty;

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 clipboard subsystem.")]
    public void SetClipboardText(string text) => SDL3.SDL.SetClipboardText(text);

    private uint? GetDeviceIdByIndex(int index)
    {
        if (index < 0 || index >= _gamepadSlots.Count) return null;
        return _gamepadSlots[index];
    }

    private int IndexOfDevice(uint deviceId)
    {
        for (int i = 0; i < _gamepadSlots.Count; i++)
        {
            if (_gamepadSlots[i] == deviceId)
                return i;
        }
        return -1;
    }

    private int AllocateSlot(uint deviceId)
    {
        for (int i = 0; i < _gamepadSlots.Count; i++)
        {
            if (_gamepadSlots[i] == null)
            {
                _gamepadSlots[i] = deviceId;
                return i;
            }
        }
        _gamepadSlots.Add(deviceId);
        return _gamepadSlots.Count - 1;
    }

    [ExcludeFromCodeCoverage(Justification = "Requires SDL3 gamepad subsystem.")]
    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
            subscription.Dispose();
        _subscriptions.Clear();

        foreach (var gamepad in _gamepads.Values)
            SDL3.SDL.CloseGamepad(gamepad);
        _gamepads.Clear();
        _gamepadSlots.Clear();
        _gamepadButtonsDown.Clear();
        _gamepadButtonsPressed.Clear();
        _gamepadButtonsReleased.Clear();
        _previousAxisActive.Clear();
        _currentAxisActive.Clear();
        _previousAxisDirection.Clear();
        _currentAxisDirection.Clear();
    }
}