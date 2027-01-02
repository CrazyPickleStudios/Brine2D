using System.Numerics;
using System.Text.Json;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Components.Joints;
using Brine2D.ECS.Serialization;
using Brine2D.Systems.Rendering;

namespace Brine2D.Tests.ECS.Serialization;

public class BrineComponentRegistrationTests : TestBase
{
    public static TheoryData<Type> EngineComponents()
    {
        var data = new TheoryData<Type>();
        foreach (var type in typeof(Component).Assembly.GetTypes()
                     .Where(t => !t.IsAbstract && !t.IsGenericTypeDefinition && typeof(Component).IsAssignableFrom(t)))
            data.Add(type);
        return data;
    }

    private static ComponentTypeRegistry BuiltIns()
    {
        var registry = new ComponentTypeRegistry();
        registry.RegisterBrineComponents();
        return registry;
    }

    // Fails when a component is added to the engine but not to RegisterBrineComponents.
    [Theory]
    [MemberData(nameof(EngineComponents))]
    public void RegisterBrineComponents_RegistersEveryEngineComponent(Type type)
    {
        Assert.True(BuiltIns().IsRegistered(type.FullName!));
    }

    // The generated metadata must read and write exactly what reflection does, or save files change.
    [Theory]
    [MemberData(nameof(EngineComponents))]
    public void GeneratedJson_MatchesReflectionJson(Type type)
    {
        var options = EntitySerializer.CreateDefaultOptions();
        var generated = BrineComponentContext.Default.GetTypeInfo(type);
        Assert.NotNull(generated);

        var ctor = type.GetConstructors().OrderBy(c => c.GetParameters().Length).First();
        var component = ctor.Invoke(new object?[ctor.GetParameters().Length]);

        var expected = JsonSerializer.Serialize(component, type, options);
        Assert.Equal(expected, JsonSerializer.Serialize(component, generated));

        var fromReflection = JsonSerializer.Deserialize(expected, type, options);
        var fromGenerated = JsonSerializer.Deserialize(expected, generated);
        Assert.Equal(
            JsonSerializer.Serialize(fromReflection, type, options),
            JsonSerializer.Serialize(fromGenerated, type, options));

        // Properties missing from a file must keep the same defaults.
        Assert.Equal(
            JsonSerializer.Serialize(JsonSerializer.Deserialize("{}", type, options), type, options),
            JsonSerializer.Serialize(JsonSerializer.Deserialize("{}", generated), type, options));
    }

    [Fact]
    public void RegisterBrineComponents_ReturnsTheNumberRegistered()
    {
        var registry = new ComponentTypeRegistry();

        Assert.Equal(registry.RegisterBrineComponents(), registry.Count);
    }

    [Fact]
    public void Snapshot_DoesNotContainTheOwningEntity()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity("Owner");
        entity.AddComponent<TransformComponent>();
        world.Flush();

        var snapshot = new AotEntitySerializer(BuiltIns()).CreateSnapshot(entity);

        Assert.False(Assert.Single(snapshot.Components).Value.TryGetProperty("entity", out _));
    }

    [Fact]
    public void Joint_WithInfiniteBreakForce_RoundTrips()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity("Joint");
        entity.AddComponent<DistanceJointComponent>(j => j.BreakTorque = 5f);
        world.Flush();
        var serializer = new AotEntitySerializer(BuiltIns());

        var target = CreateTestWorld();
        var restored = serializer.RestoreEntity(target, serializer.CreateSnapshot(entity));
        target.Flush();

        var joint = restored.GetComponent<DistanceJointComponent>();
        Assert.NotNull(joint);
        Assert.Equal(float.PositiveInfinity, joint.BreakForce);
        Assert.Equal(5f, joint.BreakTorque);
    }

    // Saves written before the entity was left out still contain it.
    [Fact]
    public void RestoreEntity_OldSaveWithEntityProperty_Loads()
    {
        var snapshot = new EntitySnapshot { Name = "Old" };
        snapshot.Components[typeof(TransformComponent).FullName!] = JsonDocument.Parse(
            """{"localPosition":{"x":3,"y":4},"entity":{"id":1,"name":"Old","world":{"entities":[null]}}}""").RootElement;
        var world = CreateTestWorld();

        var restored = new AotEntitySerializer(BuiltIns()).RestoreEntity(world, snapshot);
        world.Flush();

        Assert.Equal(new Vector2(3f, 4f), restored.GetComponent<TransformComponent>()!.LocalPosition);
    }
}
