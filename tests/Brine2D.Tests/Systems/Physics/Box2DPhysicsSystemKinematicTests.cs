using System.Numerics;
using Box2D.NET.Bindings;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.Physics;
using Brine2D.Systems.Physics;

namespace Brine2D.Tests.Systems.Physics;

public class Box2DPhysicsSystemKinematicTests : PhysicsTestBase
{
    [Fact]
    public void KinematicBody_AfterTeleportWhileMoving_BodyStaysAtTransformPosition()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        var entity = world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        var transform = entity.GetComponent<TransformComponent>()!;
        var body = entity.GetComponent<PhysicsBodyComponent>()!;
        var step = new Vector2(5f, 0f);

        system.FixedUpdate(world, FixedTime);
        for (int i = 0; i < 5; i++)
        {
            transform.Position += step;
            system.FixedUpdate(world, FixedTime);
        }

        body.Teleport(new Vector2(-300f, 0f));
        system.FixedUpdate(world, FixedTime);

        for (int i = 0; i < 5; i++)
        {
            transform.Position += step;
            system.FixedUpdate(world, FixedTime);
        }

        var bodyPosition = B2.BodyGetPosition(body.BodyId);
        Assert.Equal(transform.Position.X, bodyPosition.x, 0.01f);
        Assert.Equal(transform.Position.Y, bodyPosition.y, 0.01f);
    }

    [Fact]
    public void KinematicBody_AfterSimulationDisableAndReEnable_HasZeroLinearVelocity()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);
        system.FixedUpdate(world, FixedTime);

        var body = world.Entities.First().GetComponent<PhysicsBodyComponent>()!;

        body.IsSimulationEnabled = false;
        system.FixedUpdate(world, FixedTime);

        var transform = world.Entities.First().GetComponent<TransformComponent>()!;
        transform.LocalPosition = new Vector2(10_000f, 10_000f);

        body.IsSimulationEnabled = true;
        system.FixedUpdate(world, FixedTime);

        Assert.Equal(0f, body.LinearVelocity.X, 0.001f);
        Assert.Equal(0f, body.LinearVelocity.Y, 0.001f);
    }

    [Fact]
    public void KinematicBody_AfterSimulationDisableAndReEnable_HasZeroAngularVelocity()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);
        system.FixedUpdate(world, FixedTime);

        var body = world.Entities.First().GetComponent<PhysicsBodyComponent>()!;
        var transform = world.Entities.First().GetComponent<TransformComponent>()!;

        body.IsSimulationEnabled = false;
        system.FixedUpdate(world, FixedTime);

        transform.Rotation = MathF.PI;

        body.IsSimulationEnabled = true;
        system.FixedUpdate(world, FixedTime);

        Assert.Equal(0f, body.AngularVelocity, 0.001f);
    }

    [Fact]
    public void KinematicBody_NormalMovement_DrivesExpectedLinearVelocity()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);

        var transform = world.Entities.First().GetComponent<TransformComponent>()!;
        transform.LocalPosition = new Vector2(60f, 0f);
        system.FixedUpdate(world, FixedTime);

        var body = world.Entities.First().GetComponent<PhysicsBodyComponent>()!;
        Assert.True(body.LinearVelocity.X > 0f, "Expected positive X velocity from kinematic movement.");
        Assert.Equal(0f, body.LinearVelocity.Y, 0.001f);
    }

    [Fact]
    public void KinematicBody_Teleport_DoesNotProducePhantomVelocity()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);

        var body = world.Entities.First().GetComponent<PhysicsBodyComponent>()!;

        body.Teleport(new Vector2(5_000f, 5_000f));
        system.FixedUpdate(world, FixedTime);

        Assert.Equal(0f, body.LinearVelocity.X, 0.001f);
        Assert.Equal(0f, body.LinearVelocity.Y, 0.001f);
    }

    [Fact]
    public void KinematicBody_PositionJumpBeyondSpeedCap_ArrivesAtTarget()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        var entity = world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);

        var transform = entity.GetComponent<TransformComponent>()!;
        var body = entity.GetComponent<PhysicsBodyComponent>()!;
        transform.LocalPosition = new Vector2(30_000f, 0f);

        for (int i = 0; i < 10; i++)
            system.FixedUpdate(world, FixedTime);

        var bodyPosition = B2.BodyGetPosition(body.BodyId);
        Assert.Equal(30_000f, bodyPosition.x, 0.5f);
        Assert.Equal(0f, body.LinearVelocity.X, 0.001f);
    }

    [Fact]
    public void KinematicBody_PositionJumpBeyondSpeedCap_DoesNotLeaveBodyBehindAfterContinuedMovement()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        var entity = world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);

        var transform = entity.GetComponent<TransformComponent>()!;
        var body = entity.GetComponent<PhysicsBodyComponent>()!;
        transform.LocalPosition = new Vector2(30_000f, 0f);
        system.FixedUpdate(world, FixedTime);

        for (int i = 0; i < 5; i++)
        {
            transform.LocalPosition += new Vector2(5f, 0f);
            system.FixedUpdate(world, FixedTime);
        }

        Assert.Equal(transform.Position.X, B2.BodyGetPosition(body.BodyId).x, 0.5f);
    }

    [Fact]
    public void KinematicBody_PositionJumpUnderSpeedCap_StillDrivenByVelocity()
    {
        var world = CreateTestWorld();
        var system = new Box2DPhysicsSystem(PhysicsWorld);

        var entity = world.CreateEntity()
            .AddComponent<TransformComponent>(t => t.LocalPosition = new Vector2(0f, 0f))
            .AddComponent<PhysicsBodyComponent>(c =>
            {
                c.Shape = new CircleShape(10f);
                c.BodyType = PhysicsBodyType.Kinematic;
            });
        world.Flush();

        system.FixedUpdate(world, FixedTime);

        var transform = entity.GetComponent<TransformComponent>()!;
        var body = entity.GetComponent<PhysicsBodyComponent>()!;
        transform.LocalPosition = new Vector2(100f, 0f);
        system.FixedUpdate(world, FixedTime);

        Assert.Equal(6_000f, body.LinearVelocity.X, 1f);
    }

    [Fact]
    public void PhysicsWorld_MaxLinearSpeed_DefaultsToPositiveAndTracksSetter()
    {
        Assert.True(PhysicsWorld.MaxLinearSpeed > 0f);

        PhysicsWorld.SetMaxLinearSpeed(1234f);

        Assert.Equal(1234f, PhysicsWorld.MaxLinearSpeed);
    }
}