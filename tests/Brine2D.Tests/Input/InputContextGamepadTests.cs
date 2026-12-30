using System.Runtime.InteropServices;
using Brine2D.Events;
using Brine2D.Input;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brine2D.Tests.Input;

[Collection("SDL gamepad")]
public sealed class InputContextGamepadTests : IDisposable
{
    private readonly EventBus _publicBus = new();
    private readonly EventBus _internalBus = new();
    private readonly List<uint> _virtualDevices = [];
    private readonly List<nint> _openJoysticks = [];
    private readonly nint _name = Marshal.StringToHGlobalAnsi("Brine2D Test Pad");
    private readonly bool _gamepadReady;

    public InputContextGamepadTests()
    {
        _gamepadReady = SDL3.SDL.InitSubSystem(SDL3.SDL.InitFlags.Gamepad);
    }

    public void Dispose()
    {
        foreach (var joystick in _openJoysticks)
            SDL3.SDL.CloseJoystick(joystick);

        foreach (var id in _virtualDevices)
            SDL3.SDL.DetachVirtualJoystick(id);

        if (_gamepadReady)
            SDL3.SDL.QuitSubSystem(SDL3.SDL.InitFlags.Gamepad);

        Marshal.FreeHGlobal(_name);
    }

    private uint AttachVirtualGamepad(ushort vendorId = 0, ushort productId = 0)
    {
        Assert.True(_gamepadReady, "SDL gamepad subsystem did not initialize");

        var desc = new SDL3.SDL.VirtualJoystickDesc
        {
            Version = (uint)Marshal.SizeOf<SDL3.SDL.VirtualJoystickDesc>(),
            Type = SDL3.SDL.JoystickType.Gamepad,
            VendorID = vendorId,
            ProductID = productId,
            NAxes = (ushort)SDL3.SDL.GamepadAxis.Count,
            NButtons = (ushort)SDL3.SDL.GamepadButton.Count,
            Name = _name
        };

        var id = SDL3.SDL.AttachVirtualJoystick(in desc);
        Assert.NotEqual(0u, id);
        _virtualDevices.Add(id);
        return id;
    }

    private InputContext CreateContext() =>
        new(NullLogger<InputContext>.Instance, _publicBus, _internalBus);

    private void RaiseAdded(uint id) =>
        _internalBus.Publish(new SDL3GamepadAddedEvent(new SDL3.SDL.GamepadDeviceEvent { Which = id }));

    private void RaiseRemoved(uint id) =>
        _internalBus.Publish(new SDL3GamepadRemovedEvent(new SDL3.SDL.GamepadDeviceEvent { Which = id }));

    [Fact]
    public void GamepadPresentAtStartup_AddedEvent_DoesNotRegisterItTwice()
    {
        var id = AttachVirtualGamepad();
        using var context = CreateContext();
        var atStartup = context.ConnectedGamepadCount;
        var connected = new List<GamepadConnectedEvent>();
        _publicBus.Subscribe<GamepadConnectedEvent>(connected.Add);

        RaiseAdded(id);

        atStartup.Should().BeGreaterThanOrEqualTo(1);
        context.ConnectedGamepadCount.Should().Be(atStartup);
        context.IsGamepadConnected(atStartup).Should().BeFalse();
        connected.Should().BeEmpty();
    }

    [Fact]
    public void GamepadPresentAtStartup_Removed_LeavesNoPhantomGamepad()
    {
        var id = AttachVirtualGamepad();
        using var context = CreateContext();
        var atStartup = context.ConnectedGamepadCount;
        RaiseAdded(id);

        RaiseRemoved(id);

        context.ConnectedGamepadCount.Should().Be(atStartup - 1);
    }

    [Fact]
    public void GamepadConnectedAfterStartup_AddedEvent_TakesTheNextSlot()
    {
        var first = AttachVirtualGamepad();
        using var context = CreateContext();
        var atStartup = context.ConnectedGamepadCount;
        var connected = new List<GamepadConnectedEvent>();
        _publicBus.Subscribe<GamepadConnectedEvent>(connected.Add);
        var second = AttachVirtualGamepad();

        RaiseAdded(first);
        RaiseAdded(second);

        context.ConnectedGamepadCount.Should().Be(atStartup + 1);
        connected.Should().ContainSingle().Which.GamepadIndex.Should().Be(atStartup);
    }

    [Theory]
    [InlineData(GamepadButton.A)]
    [InlineData(GamepadButton.B)]
    [InlineData(GamepadButton.X)]
    [InlineData(GamepadButton.Y)]
    [InlineData(GamepadButton.Back)]
    [InlineData(GamepadButton.Guide)]
    [InlineData(GamepadButton.Start)]
    [InlineData(GamepadButton.LeftStick)]
    [InlineData(GamepadButton.RightStick)]
    [InlineData(GamepadButton.LeftShoulder)]
    [InlineData(GamepadButton.RightShoulder)]
    [InlineData(GamepadButton.DPadUp)]
    [InlineData(GamepadButton.DPadDown)]
    [InlineData(GamepadButton.DPadLeft)]
    [InlineData(GamepadButton.DPadRight)]
    public void ToSDLGamepadButton_RoundTripsWithToGamepadButton(GamepadButton button)
    {
        var sdl = InputMapping.ToSDLGamepadButton(button);

        InputMapping.ToGamepadButton(sdl).Should().Be(button);
    }

    [Fact]
    public void ToSDLGamepadButton_Unknown_IsInvalid()
    {
        InputMapping.ToSDLGamepadButton(GamepadButton.Unknown).Should().Be(SDL3.SDL.GamepadButton.Invalid);
    }

    [Theory]
    [InlineData(SDL3.SDL.GamepadButtonLabel.A, GamepadButtonLabel.A)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.B, GamepadButtonLabel.B)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.X, GamepadButtonLabel.X)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.Y, GamepadButtonLabel.Y)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.Cross, GamepadButtonLabel.Cross)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.Circle, GamepadButtonLabel.Circle)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.Square, GamepadButtonLabel.Square)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.Triangle, GamepadButtonLabel.Triangle)]
    [InlineData(SDL3.SDL.GamepadButtonLabel.Unknown, GamepadButtonLabel.Unknown)]
    public void ToGamepadButtonLabel_MapsEachSdlLabel(SDL3.SDL.GamepadButtonLabel sdl, GamepadButtonLabel expected)
    {
        InputMapping.ToGamepadButtonLabel(sdl).Should().Be(expected);
    }

    [Fact]
    public void GetGamepadButtonLabel_NoGamepadAtIndex_ReturnsUnknown()
    {
        AttachVirtualGamepad();
        using var context = CreateContext();

        context.GetGamepadButtonLabel(GamepadButton.A, 99).Should().Be(GamepadButtonLabel.Unknown);
        context.GetGamepadButtonLabel(GamepadButton.A, -1).Should().Be(GamepadButtonLabel.Unknown);
    }

    [Fact]
    public void GetGamepadButtonLabel_GenericGamepad_FaceButtonsUseXboxLetters()
    {
        AttachVirtualGamepad();
        using var context = CreateContext();
        var slot = context.ConnectedGamepadCount - 1;

        context.GetGamepadButtonLabel(GamepadButton.A, slot).Should().Be(GamepadButtonLabel.A);
        context.GetGamepadButtonLabel(GamepadButton.B, slot).Should().Be(GamepadButtonLabel.B);
        context.GetGamepadButtonLabel(GamepadButton.X, slot).Should().Be(GamepadButtonLabel.X);
        context.GetGamepadButtonLabel(GamepadButton.Y, slot).Should().Be(GamepadButtonLabel.Y);
    }

    [Fact]
    public void GetGamepadButtonLabel_ButtonsWithoutFaceLabel_ReturnUnknown()
    {
        AttachVirtualGamepad();
        using var context = CreateContext();
        var slot = context.ConnectedGamepadCount - 1;

        context.GetGamepadButtonLabel(GamepadButton.Start, slot).Should().Be(GamepadButtonLabel.Unknown);
        context.GetGamepadButtonLabel(GamepadButton.LeftShoulder, slot).Should().Be(GamepadButtonLabel.Unknown);
        context.GetGamepadButtonLabel(GamepadButton.DPadUp, slot).Should().Be(GamepadButtonLabel.Unknown);
        context.GetGamepadButtonLabel(GamepadButton.Unknown, slot).Should().Be(GamepadButtonLabel.Unknown);
    }

    [Fact]
    public void GetGamepadButtonLabel_SwitchProPad_SwapsAAndBAndXAndY()
    {
        AttachVirtualGamepad(vendorId: 0x057E, productId: 0x2009);
        using var context = CreateContext();
        var slot = context.ConnectedGamepadCount - 1;

        context.GetGamepadButtonLabel(GamepadButton.A, slot).Should().Be(GamepadButtonLabel.B);
        context.GetGamepadButtonLabel(GamepadButton.B, slot).Should().Be(GamepadButtonLabel.A);
        context.GetGamepadButtonLabel(GamepadButton.X, slot).Should().Be(GamepadButtonLabel.Y);
        context.GetGamepadButtonLabel(GamepadButton.Y, slot).Should().Be(GamepadButtonLabel.X);
    }

    [Fact]
    public void GetGamepadButtonLabel_PlayStationPad_UsesShapes()
    {
        AttachVirtualGamepad(vendorId: 0x054C, productId: 0x0CE6);
        using var context = CreateContext();
        var slot = context.ConnectedGamepadCount - 1;

        context.GetGamepadButtonLabel(GamepadButton.A, slot).Should().Be(GamepadButtonLabel.Cross);
        context.GetGamepadButtonLabel(GamepadButton.B, slot).Should().Be(GamepadButtonLabel.Circle);
        context.GetGamepadButtonLabel(GamepadButton.X, slot).Should().Be(GamepadButtonLabel.Square);
        context.GetGamepadButtonLabel(GamepadButton.Y, slot).Should().Be(GamepadButtonLabel.Triangle);
    }

    [Theory]
    [InlineData(0.9f, 0.15f, 1)]
    [InlineData(-0.9f, 0.15f, -1)]
    [InlineData(0.1f, 0.15f, 0)]
    [InlineData(-0.1f, 0.15f, 0)]
    [InlineData(0f, 0.15f, 0)]
    [InlineData(0.15f, 0.15f, 0)]
    [InlineData(-0.15f, 0.15f, 0)]
    [InlineData(0.2f, 0f, 1)]
    public void AxisDirectionOf_ClassifiesPushPastDeadzone(float value, float deadzone, int expected)
    {
        InputContext.AxisDirectionOf(value, deadzone).Should().Be(expected);
    }

    private (InputContext Context, IInputContext Input, nint Joystick, int Slot) StartWithVirtualStick()
    {
        var id = AttachVirtualGamepad();
        var joystick = SDL3.SDL.OpenJoystick(id);
        Assert.NotEqual(nint.Zero, joystick);
        _openJoysticks.Add(joystick);

        var context = CreateContext();
        var input = (IInputContext)context;
        input.Update();
        return (context, input, joystick, context.ConnectedGamepadCount - 1);
    }

    private static void PushStick(nint joystick, SDL3.SDL.GamepadAxis axis, float value)
    {
        Assert.True(SDL3.SDL.SetJoystickVirtualAxis(joystick, (int)axis, (short)(value * 32767f)));
        SDL3.SDL.UpdateJoysticks();
    }

    [Fact]
    public void Defaults_DeadzoneIsPointTwoAndPressThresholdIsPointFive()
    {
        using var context = CreateContext();

        context.GamepadDeadzone.Should().Be(0.2f);
        context.GamepadPressThreshold.Should().Be(0.5f);
    }

    [Fact]
    public void PressThreshold_IsClampedToZeroAndOne()
    {
        using var context = CreateContext();

        context.GamepadPressThreshold = 3f;
        context.GamepadPressThreshold.Should().Be(1f);

        context.GamepadPressThreshold = -1f;
        context.GamepadPressThreshold.Should().Be(0f);
    }

    [Fact]
    public void StickPush_BetweenDeadzoneAndThreshold_DoesNotCountAsAPress()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.35f);
        input.Update();

        input.IsGamepadAxisPressed(GamepadAxis.LeftX, slot).Should().BeFalse();
        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
        input.GetGamepadAxis(GamepadAxis.LeftX, slot).Should().BeGreaterThan(0.3f);
    }

    [Fact]
    public void StickPush_PastThreshold_CountsAsAPress()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.7f);
        input.Update();

        input.IsGamepadAxisPressed(GamepadAxis.LeftX, slot).Should().BeTrue();
        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeTrue();
    }

    [Fact]
    public void LoweringTheThreshold_LetsAGentlerPushPress()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        context.GamepadPressThreshold = 0.25f;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.35f);
        input.Update();

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeTrue();
    }

    [Fact]
    public void ThresholdBelowDeadzone_IsRaisedToTheDeadzone()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        context.GamepadPressThreshold = 0f;
        context.GamepadDeadzone = 0.4f;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.3f);
        input.Update();

        input.IsGamepadAxisPressed(GamepadAxis.LeftX, slot).Should().BeFalse();
    }

    [Fact]
    public void StickPush_BetweenDeadzoneAndThreshold_StillMovesAnalogValues()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.35f);
        input.Update();

        new GamepadAxisBinding(GamepadAxis.LeftX, slot).ReadValue(input).Should().BeGreaterThan(0f);
        new GamepadAxisBinding(GamepadAxis.LeftX, slot).IsDown(input).Should().BeFalse();
    }

    [Fact]
    public void AxisDirection_PushLeft_PressesNegativeOnly()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, -0.8f);
        input.Update();

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Negative, slot).Should().BeTrue();
        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
        input.IsGamepadAxisDirectionReleased(GamepadAxis.LeftX, GamepadAxisDirection.Negative, slot).Should().BeFalse();
    }

    [Fact]
    public void AxisDirection_HeldAcrossFrames_PressesOnlyOnTheFirstFrame()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.8f);
        input.Update();

        input.Update();

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
        input.IsGamepadAxisDirectionReleased(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
    }

    [Fact]
    public void AxisDirection_ReturnToCenter_ReleasesTheDirection()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.8f);
        input.Update();

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0f);
        input.Update();

        input.IsGamepadAxisDirectionReleased(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeTrue();
        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
    }

    [Fact]
    public void AxisDirection_FlickAcrossCenter_PressesNewDirectionAndReleasesOldOne()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, -0.8f);
        input.Update();

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.8f);
        input.Update();

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeTrue();
        input.IsGamepadAxisDirectionReleased(GamepadAxis.LeftX, GamepadAxisDirection.Negative, slot).Should().BeTrue();
        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Negative, slot).Should().BeFalse();
        input.IsGamepadAxisPressed(GamepadAxis.LeftX, slot).Should().BeFalse("the sign-blind query cannot see a flick");
    }

    [Fact]
    public void AxisDirection_InsideDeadzone_DoesNotPress()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.05f);
        input.Update();

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
    }

    [Fact]
    public void AxisDirection_NoGamepadInSlot_ReturnsFalse()
    {
        var (context, input, _, slot) = StartWithVirtualStick();
        using var _ = context;

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot + 5).Should().BeFalse();
        input.IsGamepadAxisDirectionReleased(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot + 5).Should().BeFalse();
    }

    [Fact]
    public void AxisDirection_Disconnect_ClearsTheDirectionState()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        var id = _virtualDevices[^1];
        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.8f);
        input.Update();

        RaiseRemoved(id);
        input.Update();

        input.IsGamepadAxisDirectionPressed(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
        input.IsGamepadAxisDirectionReleased(GamepadAxis.LeftX, GamepadAxisDirection.Positive, slot).Should().BeFalse();
    }

    [Fact]
    public void StickDirectionBinding_LeftAndRightActions_RespondToTheirOwnDirectionOnly()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        var left = new InputAction("Left", new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Left, slot));
        var right = new InputAction("Right", new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right, slot));

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, 0.9f);
        input.Update();

        right.IsPressed(input).Should().BeTrue();
        right.IsDown(input).Should().BeTrue();
        right.ReadValue(input).Should().BeGreaterThan(0.5f);
        left.IsPressed(input).Should().BeFalse();
        left.IsDown(input).Should().BeFalse();
        left.ReadValue(input).Should().Be(0f);

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftX, -0.9f);
        input.Update();

        left.IsPressed(input).Should().BeTrue();
        right.IsPressed(input).Should().BeFalse();
        right.IsReleased(input).Should().BeTrue();
        right.IsDown(input).Should().BeFalse();
    }

    [Fact]
    public void StickDirectionBinding_UpAndDown_FollowTheYAxis()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        var up = new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Up, slot);
        var down = new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Down, slot);

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftY, -0.9f);
        input.Update();

        up.IsPressed(input).Should().BeTrue();
        down.IsPressed(input).Should().BeFalse();

        PushStick(joystick, SDL3.SDL.GamepadAxis.LeftY, 0.9f);
        input.Update();

        down.IsPressed(input).Should().BeTrue();
        up.IsPressed(input).Should().BeFalse();
    }

    [Fact]
    public void StickDirectionBinding_RightStick_UsesTheRightStickAxes()
    {
        var (context, input, joystick, slot) = StartWithVirtualStick();
        using var _ = context;
        var rightStickRight = new GamepadStickDirectionBinding(GamepadStick.Right, GamepadStickDirection.Right, slot);
        var leftStickRight = new GamepadStickDirectionBinding(GamepadStick.Left, GamepadStickDirection.Right, slot);

        PushStick(joystick, SDL3.SDL.GamepadAxis.RightX, 0.9f);
        input.Update();

        rightStickRight.IsPressed(input).Should().BeTrue();
        leftStickRight.IsPressed(input).Should().BeFalse();
    }
}
