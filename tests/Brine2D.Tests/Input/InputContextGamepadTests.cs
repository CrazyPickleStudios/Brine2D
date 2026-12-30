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
    private readonly nint _name = Marshal.StringToHGlobalAnsi("Brine2D Test Pad");
    private readonly bool _gamepadReady;

    public InputContextGamepadTests()
    {
        _gamepadReady = SDL3.SDL.InitSubSystem(SDL3.SDL.InitFlags.Gamepad);
    }

    public void Dispose()
    {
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
    }}
