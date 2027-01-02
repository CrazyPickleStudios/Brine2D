#pragma warning disable CS0618 // AotEntitySerializer is supported until 3.0.
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Brine2D.Animation;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Serialization;
using Brine2D.Rendering;
using Brine2D.Rendering.TextureAtlas;
using Brine2D.Systems.Rendering;
using NSubstitute;

namespace Brine2D.Tests.ECS.Serialization;

public sealed class Vortex : IParticleForce
{
    public float Spin { get; set; }
    public Vector2 Evaluate(Vector2 particleWorldPosition, float deltaTime) => Vector2.Zero;
}

public sealed class UnregisteredForce : IParticleForce
{
    public Vector2 Evaluate(Vector2 particleWorldPosition, float deltaTime) => Vector2.Zero;
}

public sealed class UnsaveableComponent : Component
{
    public int Value => throw new InvalidOperationException("cannot be read");
}

[JsonSerializable(typeof(Vortex))]
internal sealed partial class VortexContext : JsonSerializerContext;

// Components that used to be lost on load, or to stop the whole save.
public class ComponentLoadFailureTests : TestBase
{
    public static TheoryData<bool> Serializers => new() { false, true };

    private static ComponentTypeRegistry BuiltIns()
    {
        var registry = new ComponentTypeRegistry();
        registry.RegisterBrineComponents();
        return registry;
    }

    private T? RoundTrip<T>(bool useAot, Action<T> configure) where T : Component, new()
    {
        var world = CreateTestWorld();
        var entity = world.CreateEntity("e");
        entity.AddComponent<T>(configure);
        world.Flush();

        var aot = new AotEntitySerializer(BuiltIns());
        var reflection = new EntitySerializer();
        var snapshot = useAot ? aot.CreateSnapshot(entity) : reflection.CreateSnapshot(entity);
        var target = CreateTestWorld();
        var restored = useAot ? aot.RestoreEntity(target, snapshot) : reflection.RestoreEntity(target, snapshot);
        target.Flush();

        return restored.GetComponent<T>();
    }

    private static AtlasRegion Region() => new("r", new Rectangle(0, 0, 1, 1), Substitute.For<ITexture>(), 1, 1);

    [Theory]
    [MemberData(nameof(Serializers))]
    public void BuiltInForces_RoundTrip(bool useAot)
    {
        var emitter = RoundTrip<ParticleEmitterComponent>(useAot, e => e.Forces =
        [
            new PointAttractor { Position = new Vector2(1, 2), Strength = 3f, MinDistance = 4f, UseInverseSquare = true },
            new DirectionalWind { Acceleration = new Vector2(5, 6) }
        ]);

        var attractor = Assert.IsType<PointAttractor>(emitter!.Forces![0]);
        Assert.Equal(new Vector2(1, 2), attractor.Position);
        Assert.Equal(3f, attractor.Strength);
        Assert.Equal(4f, attractor.MinDistance);
        Assert.True(attractor.UseInverseSquare);
        Assert.Equal(new Vector2(5, 6), Assert.IsType<DirectionalWind>(emitter.Forces[1]).Acceleration);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void RegisteredCustomForce_RoundTrips(bool useAot)
    {
        ParticleForceRegistry.Register("test.vortex", VortexContext.Default.Vortex);

        var emitter = RoundTrip<ParticleEmitterComponent>(useAot, e => e.Forces = [new Vortex { Spin = 7f }]);

        Assert.Equal(7f, Assert.IsType<Vortex>(Assert.Single(emitter!.Forces!)).Spin);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void UnregisteredForce_IsSkippedAndTheEmitterKept(bool useAot)
    {
        var emitter = RoundTrip<ParticleEmitterComponent>(useAot, e =>
        {
            e.MaxParticles = 7;
            e.Forces = [new UnregisteredForce(), new DirectionalWind()];
        });

        Assert.Equal(7, emitter!.MaxParticles);
        Assert.IsType<DirectionalWind>(Assert.Single(emitter.Forces!));
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void TexturesAndAtlasRegions_AreLeftOutAndTheEmitterKept(bool useAot)
    {
        var emitter = RoundTrip<ParticleEmitterComponent>(useAot, e =>
        {
            e.MaxParticles = 7;
            e.ParticleAtlasRegion = Region();
            e.ParticleFrames = [Region()];
            e.DeathSubEmitters =
            [
                new SubEmitterConfig
                {
                    BurstCount = 9,
                    ParticleTexture = Substitute.For<ITexture>(),
                    ParticleAtlasRegion = Region(),
                    ParticleFrames = [Region()]
                }
            ];
        });

        Assert.Equal(7, emitter!.MaxParticles);
        Assert.Equal(9, Assert.Single(emitter.DeathSubEmitters!).BurstCount);
    }

    [Theory]
    [MemberData(nameof(Serializers))]
    public void AnimatorPlayingAFrameWithACallback_IsStillSaved(bool useAot)
    {
        var animator = RoundTrip<AnimatorComponent>(useAot, a =>
        {
            var clip = new AnimationClip("walk");
            clip.AddFrame(new SpriteFrame(new Rectangle(0, 0, 8, 8))
            {
                Texture = Substitute.For<ITexture>(),
                UserData = (Action)(() => { })
            });
            a.Animator.AddAnimation(clip);
            a.Animator.Play("walk");
        });

        Assert.NotNull(animator);
    }

    [Fact]
    public void AotSave_ComponentThatCannotBeWritten_DoesNotStopTheRest()
    {
        var registry = BuiltIns();
        registry.Register<UnsaveableComponent>();
        var world = CreateTestWorld();
        var entity = world.CreateEntity("e");
        entity.AddComponent<UnsaveableComponent>();
        entity.AddComponent<TransformComponent>();
        world.Flush();

        var snapshot = new AotEntitySerializer(registry).CreateSnapshot(entity);

        Assert.Equal(typeof(TransformComponent).FullName, Assert.Single(snapshot.Components).Key);
    }
}
