using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Serialization;
using Brine2D.Physics;
using Brine2D.Rendering;
using Brine2D.Systems.Rendering;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Brine2D.Tests.ECS;

public sealed class TestAssets
{
    public ITexture Goblin { get; } = Substitute.For<ITexture>();
}

public sealed class ChaseBehavior : Behavior;

internal static class TestSpawnables
{
    [Spawnable("goblin")]
    internal static void Goblin(Entity e, TestAssets assets)
    {
        e.AddTag("enemy").AddTag("fresh");
        e.AddComponent<TransformComponent>();
        e.AddComponent<SpriteComponent>(s => s.Texture = assets.Goblin);
        e.AddComponent<PhysicsBodyComponent>(b => b.AddSubShape(new CircleShape(1f)));
        e.AddBehavior<ChaseBehavior>();

        var sword = e.World!.CreateEntity("sword");
        sword.AddComponent<TransformComponent>();
        sword.AddComponent<SpriteComponent>(s => s.Texture = assets.Goblin);
        e.AddChild(sword);
    }

    [Spawnable("goblin-red")]
    internal static void RedGoblin(Entity e) => e.AddTag("red");
}

public class SpawnableTests : TestBase
{
    private readonly ServiceProvider _services;

    public SpawnableTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TestAssets>();
        _services = services.BuildServiceProvider();
    }

    private TestAssets Assets => _services.GetRequiredService<TestAssets>();

    private EntityWorld World() => new(new ServiceProviderActivator(_services));

    // Saves one world and loads the file's contents into a fresh one.
    private IEntityWorld Reload(IEntityWorld world)
    {
        var serializer = new EntitySerializer();
        var target = World();
        serializer.RestoreWorldFromSnapshot(target, serializer.CreateWorldSnapshot(world));
        target.Flush();
        return target;
    }

    [Fact]
    public void Constants_AreGeneratedFromTheNames()
    {
        Assert.Equal("goblin", Spawnables.Goblin);
        Assert.Equal("goblin-red", Spawnables.GoblinRed);
    }

    [Fact]
    public void Spawn_SetsUpTheEntityWithServices()
    {
        var goblin = World().Spawn(Spawnables.Goblin, e => e.Name = "Bob");

        Assert.Equal("goblin", goblin.SpawnName);
        Assert.Equal("Bob", goblin.Name);
        Assert.Same(Assets.Goblin, goblin.GetComponent<SpriteComponent>()!.Texture);
    }

    [Fact]
    public void Spawn_UnknownName_Throws()
    {
        var ex = Assert.Throws<KeyNotFoundException>(() => World().Spawn("dragon"));

        Assert.Contains("dragon", ex.Message);
    }

    [Fact]
    public void Spawn_ThatFails_LeavesNoEntity()
    {
        SpawnableRegistry.Add("broken", _ => throw new InvalidOperationException("no"));
        var world = World();

        Assert.Throws<InvalidOperationException>(() => world.Spawn("broken"));
        world.Flush();

        Assert.Empty(world.Entities);
    }

    [Fact]
    public void Load_RebuildsWhatTheSaveCannotHold_AndAppliesWhatItCan()
    {
        var world = World();
        var goblin = world.Spawn(Spawnables.Goblin);
        goblin.GetComponent<TransformComponent>()!.Position = new Vector2(5, 6);
        goblin.GetComponent<SpriteComponent>()!.Tint = new Color(1, 2, 3, 4);
        goblin.RemoveTag("fresh").AddTag("hurt");
        world.Flush();

        var loaded = Reload(world).Entities.Single(e => e.SpawnName == "goblin");

        Assert.Equal(new Vector2(5, 6), loaded.GetComponent<TransformComponent>()!.Position);
        var sprite = loaded.GetComponent<SpriteComponent>()!;
        Assert.Equal(new Color(1, 2, 3, 4), sprite.Tint);
        Assert.Same(Assets.Goblin, sprite.Texture);
        Assert.NotNull(loaded.GetBehavior<ChaseBehavior>());
        Assert.Equal(["enemy", "hurt"], loaded.Tags.Order());
        Assert.Single(loaded.GetComponent<PhysicsBodyComponent>()!.SubShapes);
    }

    [Fact]
    public void Load_DoesNotDuplicateChildren_AndKeepsWhatIsNotSaved()
    {
        var world = World();
        var goblin = world.Spawn(Spawnables.Goblin);
        goblin.Children[0].GetComponent<TransformComponent>()!.LocalPosition = new Vector2(2, 0);
        var trinket = world.CreateEntity("trinket");
        goblin.AddChild(trinket);
        world.Flush();

        var loaded = Reload(world);

        Assert.Equal(3, loaded.Entities.Count);
        var parent = loaded.Entities.Single(e => e.SpawnName == "goblin");
        Assert.Equal(["sword", "trinket"], parent.Children.Select(c => c.Name).Order());
        var sword = parent.Children.Single(c => c.Name == "sword");
        Assert.Equal(new Vector2(2, 0), sword.GetComponent<TransformComponent>()!.LocalPosition);
        Assert.Same(Assets.Goblin, sword.GetComponent<SpriteComponent>()!.Texture);
    }

    [Fact]
    public void Load_DoesNotBringBackRemovedComponentsOrChildren()
    {
        var world = World();
        var goblin = world.Spawn(Spawnables.Goblin);
        goblin.RemoveComponent<PhysicsBodyComponent>();
        goblin.Children[0].Destroy();
        world.Flush();

        var loaded = Reload(world);

        var restored = Assert.Single(loaded.Entities);
        Assert.Null(restored.GetComponent<PhysicsBodyComponent>());
        Assert.Empty(restored.Children);
    }

    [Fact]
    public void Load_NameNoLongerRegistered_RestoresSavedValues()
    {
        var snapshot = new EntitySnapshot { Name = "old", Spawn = "removed-monster" };
        var world = World();

        var entity = new EntitySerializer().RestoreEntity(world, snapshot);
        world.Flush();

        Assert.Equal("old", entity.Name);
        Assert.Equal("removed-monster", entity.SpawnName);
    }
}
