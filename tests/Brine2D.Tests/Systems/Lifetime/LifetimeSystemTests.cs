using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.Systems.Lifetime;

namespace Brine2D.Tests.Systems.Lifetime;

public class LifetimeSystemTests : TestBase
{
    private static GameTime Step(double seconds) => new(TimeSpan.Zero, TimeSpan.FromSeconds(seconds));

    [Fact]
    public void Update_BeforeDuration_KeepsEntityAndAdvancesElapsed()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 1f);
        world.Flush();
        using var system = new LifetimeSystem();

        system.Update(world, Step(0.4));
        world.Flush();

        Assert.True(entity.IsActive);
        Assert.Equal(0.4f, entity.GetComponent<LifetimeComponent>()!.Elapsed, 3);
        Assert.Equal(0.6f, entity.GetComponent<LifetimeComponent>()!.Remaining, 3);
    }

    [Fact]
    public void Update_AfterDuration_DestroysEntity()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 1f);
        world.Flush();
        using var system = new LifetimeSystem();

        system.Update(world, Step(0.6));
        system.Update(world, Step(0.6));
        world.Flush();

        Assert.False(entity.IsActive);
        Assert.Null(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_ZeroDuration_DestroysOnFirstUpdate()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<LifetimeComponent>();
        world.Flush();
        using var system = new LifetimeSystem();

        system.Update(world, Step(0.016));
        world.Flush();

        Assert.Null(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_OnlyExpiredEntitiesAreDestroyed()
    {
        var world = CreateTestWorld();
        var shortLived = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 0.5f);
        var longLived = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 5f);
        var untimed = world.CreateEntity();
        world.Flush();
        using var system = new LifetimeSystem();

        system.Update(world, Step(1.0));
        world.Flush();

        Assert.Null(world.GetEntityById(shortLived.Id));
        Assert.NotNull(world.GetEntityById(longLived.Id));
        Assert.NotNull(world.GetEntityById(untimed.Id));
    }

    [Fact]
    public void Reset_RestartsCountdown()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 1f);
        world.Flush();
        using var system = new LifetimeSystem();
        system.Update(world, Step(0.9));

        entity.GetComponent<LifetimeComponent>()!.Reset();
        system.Update(world, Step(0.9));
        world.Flush();

        Assert.NotNull(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_PausedWorld_DoesNotAdvanceLifetime()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 1f);
        world.AddSystem<LifetimeSystem>();
        world.Flush();
        world.IsPaused = true;

        world.Update(Step(5.0));

        Assert.Equal(0f, entity.GetComponent<LifetimeComponent>()!.Elapsed);
        Assert.NotNull(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_RegisteredInWorld_DestroysExpiredEntity()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 0.1f);
        world.AddSystem<LifetimeSystem>();
        world.Flush();

        world.Update(Step(0.2));
        world.Flush();

        Assert.Null(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_WorldChange_RebuildsQuery()
    {
        var first = CreateTestWorld();
        var second = CreateTestWorld();
        var entity = second.CreateEntity().AddComponent<LifetimeComponent>(l => l.Duration = 0.1f);
        first.Flush();
        second.Flush();
        using var system = new LifetimeSystem();

        system.Update(first, Step(0.2));
        system.Update(second, Step(0.2));
        second.Flush();

        Assert.Null(second.GetEntityById(entity.Id));
    }

    [Fact]
    public void Duration_Negative_Throws()
    {
        var lifetime = new LifetimeComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => lifetime.Duration = -1f);
    }

    [Fact]
    public void Elapsed_Negative_Throws()
    {
        var lifetime = new LifetimeComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => lifetime.Elapsed = -0.1f);
    }

    [Fact]
    public void IsExpired_ReflectsElapsedAgainstDuration()
    {
        var lifetime = new LifetimeComponent { Duration = 1f };

        Assert.False(lifetime.IsExpired);

        lifetime.Elapsed = 1f;

        Assert.True(lifetime.IsExpired);
        Assert.Equal(0f, lifetime.Remaining);
    }
}
