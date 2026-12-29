using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.Systems.Tween;
using Brine2D.UI;

namespace Brine2D.Tests.Systems.Tween;

public class PositionTweenSystemTests : TestBase
{
    private static GameTime Step(double seconds) => new(TimeSpan.Zero, TimeSpan.FromSeconds(seconds));

    private static Entity CreateTweened(IEntityWorld world, Action<PositionTweenComponent> configure, Vector2? start = null)
    {
        var entity = world.CreateEntity();
        entity.AddComponent<TransformComponent>(t => t.LocalPosition = start ?? Vector2.Zero);
        entity.AddComponent(configure);
        world.Flush();
        return entity;
    }

    [Fact]
    public void Update_MidTween_InterpolatesLinearly()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 50f);
            t.Duration = 2f;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(0.5));

        var position = entity.GetComponent<TransformComponent>()!.LocalPosition;
        Assert.Equal(25f, position.X, 3);
        Assert.Equal(12.5f, position.Y, 3);
    }

    [Fact]
    public void Update_NoFrom_StartsFromCurrentPosition()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
        }, start: new Vector2(40f, 0f));
        using var system = new PositionTweenSystem();

        system.Update(world, Step(0.5));

        Assert.Equal(70f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }

    [Fact]
    public void Update_UsesEasingFunction()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
            t.Easing = _ => 0.25f;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(0.5));

        Assert.Equal(25f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }

    [Fact]
    public void Update_PastDuration_SnapsToEndAndCompletesOnce()
    {
        var world = CreateTestWorld();
        var completions = 0;
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(10f, 10f);
            t.Duration = 1f;
            t.OnComplete = () => completions++;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(5));
        system.Update(world, Step(1));

        Assert.Equal(new Vector2(10f, 10f), entity.GetComponent<TransformComponent>()!.LocalPosition);
        Assert.True(entity.GetComponent<PositionTweenComponent>()!.IsComplete);
        Assert.Equal(1, completions);
    }

    [Fact]
    public void Update_DestroyOnComplete_DestroysEntity()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = Vector2.One;
            t.Duration = 1f;
            t.DestroyOnComplete = true;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(1));
        world.Flush();

        Assert.Null(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_WithoutDestroyOnComplete_KeepsEntity()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = Vector2.One;
            t.Duration = 1f;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(1));
        world.Flush();

        Assert.NotNull(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_DelayDefersStartAndCarriesRemainder()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
            t.Delay = 0.5f;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(0.25));
        Assert.Equal(0f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);

        system.Update(world, Step(0.5));
        Assert.Equal(25f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }

    [Fact]
    public void Update_Loop_WrapsAround()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
            t.LoopMode = UITweenLoopMode.Loop;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(1.25));

        Assert.Equal(25f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
        Assert.False(entity.GetComponent<PositionTweenComponent>()!.IsComplete);
    }

    [Fact]
    public void Update_PingPong_ReversesDirection()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
            t.LoopMode = UITweenLoopMode.PingPong;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(1.25));

        Assert.Equal(75f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }

    [Fact]
    public void Update_LoopingTween_NeverCompletesOrDestroys()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.To = Vector2.One;
            t.Duration = 1f;
            t.LoopMode = UITweenLoopMode.Loop;
            t.DestroyOnComplete = true;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(10));
        world.Flush();

        Assert.NotNull(world.GetEntityById(entity.Id));
    }

    [Fact]
    public void Update_Paused_DoesNotAdvance()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
            t.IsPaused = true;
        });
        using var system = new PositionTweenSystem();

        system.Update(world, Step(0.5));

        Assert.Equal(0f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }

    [Fact]
    public void Update_EntityWithoutTransform_IsSkipped()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity().AddComponent<PositionTweenComponent>(t => t.To = Vector2.One);
        world.Flush();
        using var system = new PositionTweenSystem();

        var act = () => system.Update(world, Step(0.5));

        Assert.Null(Record.Exception(act));
        Assert.False(entity.GetComponent<PositionTweenComponent>()!.IsComplete);
    }

    [Fact]
    public void Restart_AfterCompletion_PlaysAgainFromCurrentPosition()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
        });
        using var system = new PositionTweenSystem();
        system.Update(world, Step(1));
        var tween = entity.GetComponent<PositionTweenComponent>()!;
        tween.To = new Vector2(200f, 0f);

        tween.Restart();
        system.Update(world, Step(0.5));

        Assert.False(tween.IsComplete);
        Assert.Equal(150f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }

    [Fact]
    public void Restart_ReplaysTheDelay()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
            t.Delay = 0.5f;
        });
        var transform = entity.GetComponent<TransformComponent>()!;
        var tween = entity.GetComponent<PositionTweenComponent>()!;
        using var system = new PositionTweenSystem();
        system.Update(world, Step(1.5));
        Assert.True(tween.IsComplete);

        tween.Restart();
        system.Update(world, Step(0.25));

        Assert.Equal(100f, transform.LocalPosition.X, 3);
        Assert.Equal(0.5f, tween.Delay, 3);

        system.Update(world, Step(0.5));

        Assert.Equal(25f, transform.LocalPosition.X, 3);
    }

    [Fact]
    public void Duration_NonPositive_Throws()
    {
        var tween = new PositionTweenComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => tween.Duration = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => tween.Duration = -1f);
    }

    [Fact]
    public void Delay_Negative_Throws()
    {
        var tween = new PositionTweenComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => tween.Delay = -0.1f);
    }

    [Fact]
    public void Update_WhenWorldIsPaused_DoesNotAdvanceThroughWorldUpdate()
    {
        var world = CreateTestWorld();
        var entity = CreateTweened(world, t =>
        {
            t.From = Vector2.Zero;
            t.To = new Vector2(100f, 0f);
            t.Duration = 1f;
        });
        world.AddSystem<PositionTweenSystem>();
        world.IsPaused = true;

        world.Update(Step(0.5));

        Assert.Equal(0f, entity.GetComponent<TransformComponent>()!.LocalPosition.X, 3);
    }
}
