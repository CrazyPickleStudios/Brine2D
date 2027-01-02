using System.Numerics;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.Physics;
using Brine2D.Systems.Physics;

namespace Brine2D.Tests.Physics;

// A body made of several shapes should still collide as one thing.
public class CompoundBodyEventTests : PhysicsTestBase
{
    public CompoundBodyEventTests() : base(gravity: Vector2.Zero) { }

    // Two boxes side by side, covering x from -50 to 150.
    private static void TwoBoxes(PhysicsBodyComponent body, bool trigger)
    {
        body.BodyType = PhysicsBodyType.Static;
        body.IsTrigger = trigger;
        body.Shape = new BoxShape(100, 100);
        body.AddSubShape(new PolygonShape([new(50, -50), new(150, -50), new(150, 50), new(50, 50)]), trigger);
    }

    [Fact]
    public void MovingThroughACompoundTrigger_EntersOnce_AndExitsOnce()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        var zone = world.CreateEntity()
            .AddComponent<TransformComponent>()
            .AddComponent<PhysicsBodyComponent>(c => TwoBoxes(c, trigger: true))
            .GetComponent<PhysicsBodyComponent>()!;
        var visitor = world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(-200, 0))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.BodyType = PhysicsBodyType.Kinematic;
                c.Shape = new CircleShape(10);
            });
        world.Flush();

        int enters = 0, exits = 0;
        zone.OnTriggerEnter += _ => enters++;
        zone.OnTriggerExit += _ => exits++;

        var transform = visitor.GetComponent<TransformComponent>()!;
        var exitsWhileInside = 0;

        for (var x = -200f; x <= 300f; x += 5f)
        {
            transform.LocalPosition = new Vector2(x, 0);
            system.FixedUpdate(world, FixedTime);
            if (x is > -40 and < 140) exitsWhileInside += exits;
        }

        Assert.Equal(0, exitsWhileInside);
        Assert.Equal((1, 1), (enters, exits));
    }

    [Fact]
    public void SlidingAcrossACompoundFloor_EntersOnce_AndExitsOnce()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        var floor = world.CreateEntity()
            .AddComponent<TransformComponent>()
            .AddComponent<PhysicsBodyComponent>(c => TwoBoxes(c, trigger: false))
            .GetComponent<PhysicsBodyComponent>()!;
        var ball = world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(-30, -59.5f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10);
                c.GravityScale = 0;
                c.InitialLinearVelocity = new Vector2(100, 0);
            })
            .GetComponent<PhysicsBodyComponent>()!;
        world.Flush();

        int enters = 0, exits = 0;
        floor.OnCollisionEnter += (_, _) => enters++;
        floor.OnCollisionExit += _ => exits++;

        for (var i = 0; i < 60; i++)
        {
            // Pressed gently down so it stays touching.
            ball.LinearVelocity = new Vector2(100, 5);
            system.FixedUpdate(world, FixedTime);
        }

        Assert.Equal((1, 0), (enters, exits));

        for (var i = 0; i < 120; i++)
        {
            ball.LinearVelocity = new Vector2(100, -50);
            system.FixedUpdate(world, FixedTime);
        }

        Assert.Equal((1, 1), (enters, exits));
    }
}
