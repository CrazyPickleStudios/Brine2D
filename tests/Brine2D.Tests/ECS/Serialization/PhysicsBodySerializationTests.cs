#pragma warning disable CS0618 // AotEntitySerializer is supported until 3.0.
using System.Numerics;
using System.Text.Json;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Serialization;
using Brine2D.Physics;

namespace Brine2D.Tests.ECS.Serialization;

public class PhysicsBodySerializationTests : TestBase
{
    private static readonly Vector2[] Triangle = [new(0, 0), new(10, 0), new(0, 10)];

    // Both serializers must read and write bodies the same way.
    public static TheoryData<bool> Serializers => new() { false, true };

    private PhysicsBodyComponent? RoundTrip(bool useAot, Action<PhysicsBodyComponent> configure)
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity("Body");
        entity.AddComponent<PhysicsBodyComponent>(configure);
        world.Flush();

        var registry = new ComponentTypeRegistry();
        registry.RegisterBrineComponents();
        var aot = new AotEntitySerializer(registry);
        var reflection = new EntitySerializer();

        var snapshot = useAot ? aot.CreateSnapshot(entity) : reflection.CreateSnapshot(entity);
        var target = CreateTestWorld();
        var restored = useAot ? aot.RestoreEntity(target, snapshot) : reflection.RestoreEntity(target, snapshot);
        target.Flush();

        return restored.GetComponent<PhysicsBodyComponent>();
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void CircleBoxAndCapsule_RoundTrip(bool useAot)
    {
        ShapeDefinition[] shapes =
        [
            new CircleShape(5f) { Offset = new Vector2(1, 2) },
            new BoxShape(4f, 6f) { Offset = new Vector2(3, 4), Angle = 0.5f },
            new CapsuleShape(new Vector2(0, -5), new Vector2(0, 5), 2f) { Offset = new Vector2(5, 6) }
        ];

        foreach (var shape in shapes)
            Assert.Equal(shape, RoundTrip(useAot, b => b.Shape = shape)!.Shape);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void Polygon_RoundTrips(bool useAot)
    {
        var body = RoundTrip(useAot, b => b.Shape = new PolygonShape(Triangle, 1.5f) { Offset = new Vector2(7, 8) });

        var polygon = Assert.IsType<PolygonShape>(body!.Shape);
        Assert.Equal(Triangle, polygon.Vertices);
        Assert.Equal(1.5f, polygon.Radius);
        Assert.Equal(new Vector2(7, 8), polygon.Offset);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void SegmentOnStaticBody_RoundTrips(bool useAot)
    {
        var shape = new SegmentShape(new Vector2(0, 0), new Vector2(10, 0)) { Offset = new Vector2(1, 1) };

        var body = RoundTrip(useAot, b =>
        {
            b.BodyType = PhysicsBodyType.Static;
            b.Shape = shape;
        });

        Assert.Equal(shape, body!.Shape);
        Assert.Equal(PhysicsBodyType.Static, body.BodyType);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void ChainOnStaticBody_RoundTrips(bool useAot)
    {
        var body = RoundTrip(useAot, b =>
        {
            b.BodyType = PhysicsBodyType.Static;
            b.Shape = new ChainShape(Triangle, isLoop: true)
            {
                SegmentMaterials = [(0.1f, 0.2f), (0.3f, 0.4f), (0.5f, 0.6f)]
            };
        });

        var chain = Assert.IsType<ChainShape>(body!.Shape);
        Assert.Equal(Triangle, chain.Points);
        Assert.True(chain.IsLoop);
        Assert.Equal([(0.1f, 0.2f), (0.3f, 0.4f), (0.5f, 0.6f)], chain.SegmentMaterials!);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void SubShapes_RoundTripWithTheirSettings(bool useAot)
    {
        var body = RoundTrip(useAot, b =>
        {
            b.BodyType = PhysicsBodyType.Static;
            var sub = b.AddSubShape(new CircleShape(3f), isTrigger: true, friction: 0.25f, restitution: 0.75f);
            sub.Layer = 2;
            sub.CategoryBits = 8;
            sub.CollisionMask = 16;
            sub.GroupIndex = -1;
            sub.EnableHitEvents = false;
            b.AddSubShape(new SegmentShape(Vector2.Zero, Vector2.UnitX));
        });

        Assert.Equal(2, body!.SubShapes.Count);
        var first = body.SubShapes[0];
        Assert.Equal(new CircleShape(3f), first.Definition);
        Assert.True(first.IsTrigger);
        Assert.Equal(0.25f, first.Friction);
        Assert.Equal(0.75f, first.Restitution);
        Assert.Equal(2, first.Layer);
        Assert.Equal(8UL, first.CategoryBits);
        Assert.Equal(16UL, first.CollisionMask);
        Assert.Equal(-1, first.GroupIndex);
        Assert.False(first.EnableHitEvents);
        Assert.IsType<SegmentShape>(body.SubShapes[1].Definition);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void BodyWithCollisionFilterCallback_IsStillSaved(bool useAot)
    {
        var body = RoundTrip(useAot, b =>
        {
            b.Mass = 3f;
            b.ShouldCollide = _ => true;
        });

        Assert.Equal(3f, body!.Mass);
    }

    // Older saves wrote every shape as an empty object, so the geometry can't be recovered.
    [Theory]
    [MemberData(nameof(Serializers))]
    public void OldSaveWithEmptyShape_LoadsTheBodyWithoutAShape(bool useAot)
    {
        var snapshot = new EntitySnapshot { Name = "Old" };
        snapshot.Components[typeof(PhysicsBodyComponent).FullName!] =
            JsonDocument.Parse("""{"shape":{},"mass":4}""").RootElement;
        var registry = new ComponentTypeRegistry();
        registry.RegisterBrineComponents();
        var world = CreateTestWorld();

        var restored = useAot
            ? new AotEntitySerializer(registry).RestoreEntity(world, snapshot)
            : new EntitySerializer().RestoreEntity(world, snapshot);
        world.Flush();

        var body = restored.GetComponent<PhysicsBodyComponent>();
        Assert.NotNull(body);
        Assert.Null(body.Shape);
        Assert.Equal(4f, body.Mass);
    }

    [Fact]
    public void AotRestore_ComponentThatCannotBeRead_DoesNotStopTheRest()
    {
        var snapshot = new EntitySnapshot { Name = "Mixed" };
        snapshot.Components[typeof(PhysicsBodyComponent).FullName!] =
            JsonDocument.Parse("""{"mass":-1}""").RootElement;
        snapshot.Components[typeof(TransformComponent).FullName!] = JsonDocument.Parse("{}").RootElement;
        var registry = new ComponentTypeRegistry();
        registry.RegisterBrineComponents();
        var world = CreateTestWorld();

        var restored = new AotEntitySerializer(registry).RestoreEntity(world, snapshot);
        world.Flush();

        Assert.NotNull(restored.GetComponent<TransformComponent>());
        Assert.Null(restored.GetComponent<PhysicsBodyComponent>());
    }
}
