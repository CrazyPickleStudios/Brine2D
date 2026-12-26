using System.Numerics;
using Brine2D.Events;
using Brine2D.Input;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL.PostProcessing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brine2D.Tests.Input;

public sealed class InputContextViewportTests : IDisposable
{
    private readonly EventBus _publicBus = new();
    private readonly EventBus _internalBus = new();
    private readonly InputContext _context;

    public InputContextViewportTests()
    {
        var viewport = new Viewport(new LetterboxDesignResolution(1280, 720), 1920, 1200);
        _context = new InputContext(NullLogger<InputContext>.Instance, _publicBus, _internalBus, null, viewport);
    }

    public void Dispose()
    {
        _context.Dispose();
    }

    private void Move(float x, float y, float xrel = 0f, float yrel = 0f) =>
        _internalBus.Publish(new SDL3MouseMotionEvent(new SDL3.SDL.MouseMotionEvent { X = x, Y = y, XRel = xrel, YRel = yrel }));

    [Fact]
    public void MousePosition_WithFixedResolution_IsInDesignSpace()
    {
        Move(960f, 600f);

        _context.MousePosition.Should().Be(new Vector2(640f, 360f));
    }

    [Fact]
    public void WindowMousePosition_StaysInWindowSpace()
    {
        Move(960f, 600f);

        _context.WindowMousePosition.Should().Be(new Vector2(960f, 600f));
    }

    [Fact]
    public void MouseDelta_WithFixedResolution_IsScaledToDesignSpace()
    {
        Move(960f, 600f, 6f, 6f);

        _context.MouseDelta.Should().Be(new Vector2(4f, 4f));
    }

    [Fact]
    public void IsMouseInViewport_IsFalseOverBars_AndTrueOverGameArea()
    {
        Move(5f, 5f);
        _context.IsMouseInViewport.Should().BeFalse();

        Move(960f, 600f);
        _context.IsMouseInViewport.Should().BeTrue();
    }

    [Fact]
    public void MouseMovedEvent_CarriesDesignSpacePositionAndDelta()
    {
        MouseMovedEvent? received = null;
        _publicBus.Subscribe<MouseMovedEvent>(e => received = e);

        Move(960f, 600f, 6f, 6f);

        received.Should().NotBeNull();
        received!.Position.Should().Be(new Vector2(640f, 360f));
        received.Delta.Should().Be(new Vector2(4f, 4f));
    }

    [Fact]
    public void MouseButtonPressedEvent_CarriesDesignSpacePosition()
    {
        MouseButtonPressedEvent? received = null;
        _publicBus.Subscribe<MouseButtonPressedEvent>(e => received = e);
        Move(960f, 600f);

        _internalBus.Publish(new SDL3MouseButtonDownEvent(new SDL3.SDL.MouseButtonEvent { Button = 1 }));

        received.Should().NotBeNull();
        received!.Position.Should().Be(new Vector2(640f, 360f));
    }

    [Fact]
    public void MouseButtonReleasedEvent_CarriesDesignSpacePosition()
    {
        MouseButtonReleasedEvent? received = null;
        _publicBus.Subscribe<MouseButtonReleasedEvent>(e => received = e);
        Move(960f, 600f);

        _internalBus.Publish(new SDL3MouseButtonUpEvent(new SDL3.SDL.MouseButtonEvent { Button = 1 }));

        received.Should().NotBeNull();
        received!.Position.Should().Be(new Vector2(640f, 360f));
    }

    [Fact]
    public void WithoutViewport_PositionsAreUnchangedAndAlwaysInViewport()
    {
        using var context = new InputContext(NullLogger<InputContext>.Instance, new EventBus(), _internalBus);

        Move(5f, 5f, 2f, 3f);

        context.MousePosition.Should().Be(new Vector2(5f, 5f));
        context.WindowMousePosition.Should().Be(new Vector2(5f, 5f));
        context.MouseDelta.Should().Be(new Vector2(2f, 3f));
        context.IsMouseInViewport.Should().BeTrue();
    }

    [Fact]
    public void WithNonFixedViewport_PositionsAreUnchanged()
    {
        using var context = new InputContext(
            NullLogger<InputContext>.Instance, new EventBus(), _internalBus, null, new Viewport(null, 1920, 1200));

        Move(5f, 5f);

        context.MousePosition.Should().Be(new Vector2(5f, 5f));
        context.IsMouseInViewport.Should().BeTrue();
    }
}
