using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Systems;
using Brine2D.Physics;
using Brine2D.Rendering;
using Brine2D.Systems.Physics;
using NSubstitute;

namespace Brine2D.Tests.Systems.Physics;

public class Box2DDebugDrawSystemTests : PhysicsTestBase
{
    [Fact]
    public void RenderOrder_IsDebugPlusOne()
    {
        var system = new Box2DDebugDrawSystem(PhysicsWorld);
        Assert.Equal(SystemRenderOrder.Debug + 1, system.RenderOrder);
    }

    [Fact]
    public void DefaultProperties_AreCorrect()
    {
        var system = new Box2DDebugDrawSystem(PhysicsWorld);

        Assert.True(system.DrawShapes);
        Assert.True(system.DrawJoints);
        Assert.False(system.DrawBounds);
        Assert.False(system.DrawMass);
        Assert.False(system.DrawContacts);
        Assert.False(system.DrawContactNormals);
    }

    [Fact]
    public void Properties_CanBeToggled()
    {
        var system = new Box2DDebugDrawSystem(PhysicsWorld);

        system.DrawShapes = false;
        system.DrawBounds = true;
        system.DrawMass = true;
        system.DrawContacts = true;
        system.DrawContactNormals = true;

        Assert.False(system.DrawShapes);
        Assert.True(system.DrawBounds);
        Assert.True(system.DrawMass);
        Assert.True(system.DrawContacts);
        Assert.True(system.DrawContactNormals);
    }

    [Fact]
    public void IsEnabled_DefaultTrue()
    {
        var system = new Box2DDebugDrawSystem(PhysicsWorld);
        Assert.True(system.IsEnabled);
    }

    [Fact]
    public void IsEnabled_CanBeDisabled()
    {
        var system = new Box2DDebugDrawSystem(PhysicsWorld);
        system.IsEnabled = false;
        Assert.False(system.IsEnabled);
    }

    private (IEntityWorld world, Box2DPhysicsSystem physics) CreateWorldWithStaticBox()
    {
        var world = CreateTestWorld();
        var physics = new Box2DPhysicsSystem(PhysicsWorld);

        world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(100f, 50f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new BoxShape(40f, 20f);
                c.BodyType = PhysicsBodyType.Static;
            });
        world.Flush();
        physics.FixedUpdate(world, FixedTime);
        return (world, physics);
    }

    [Fact]
    public void Render_CameraSetAndRendererHasNoCamera_TransformsThroughCamera()
    {
        var (world, _) = CreateWorldWithStaticBox();
        var camera = Substitute.For<ICamera>();
        camera.WorldToScreen(Arg.Any<Vector2>()).Returns(ci => ci.Arg<Vector2>() + new Vector2(1000f, 1000f));
        camera.Zoom.Returns(1f);
        var renderer = Substitute.For<IRenderer>();
        renderer.Camera.Returns((ICamera?)null);

        using var system = new Box2DDebugDrawSystem(PhysicsWorld) { Camera = camera };
        system.Render(world, renderer, default);

        camera.Received().WorldToScreen(Arg.Any<Vector2>());
        renderer.Received().DrawLine(Arg.Is<float>(x => x > 900f), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<Color>(), Arg.Any<float>());
    }

    [Fact]
    public void Render_CameraSetAndRendererHasCamera_DoesNotApplyCameraTwice()
    {
        var (world, _) = CreateWorldWithStaticBox();
        var camera = Substitute.For<ICamera>();
        camera.WorldToScreen(Arg.Any<Vector2>()).Returns(ci => ci.Arg<Vector2>() + new Vector2(1000f, 1000f));
        camera.Zoom.Returns(1f);
        var renderer = Substitute.For<IRenderer>();
        renderer.Camera.Returns(camera);

        using var system = new Box2DDebugDrawSystem(PhysicsWorld) { Camera = camera };
        system.Render(world, renderer, default);

        camera.DidNotReceive().WorldToScreen(Arg.Any<Vector2>());
        renderer.Received().DrawLine(Arg.Is<float>(x => x > 50f && x < 150f), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<Color>(), Arg.Any<float>());
    }

    [Fact]
    public void Render_NoCamera_DrawsInRawWorldSpace()
    {
        var (world, _) = CreateWorldWithStaticBox();
        var renderer = Substitute.For<IRenderer>();

        using var system = new Box2DDebugDrawSystem(PhysicsWorld);
        system.Render(world, renderer, default);

        renderer.Received().DrawLine(Arg.Is<float>(x => x > 50f && x < 150f), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<Color>(), Arg.Any<float>());
    }
}