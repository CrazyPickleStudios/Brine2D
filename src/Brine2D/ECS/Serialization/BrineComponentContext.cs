using System.Text.Json.Serialization;
using Brine2D.Animation;
using Brine2D.ECS.Components;
using Brine2D.ECS.Components.Joints;
using Brine2D.Systems.AI;
using Brine2D.Systems.Audio;
using Brine2D.Systems.Input;
using Brine2D.Systems.Lifetime;
using Brine2D.Systems.Rendering;
using Brine2D.Systems.Tween;
using Brine2D.Tilemap;

namespace Brine2D.ECS.Serialization;

/// <summary>
/// Source-generated JSON metadata for the built-in components. The options must match
/// <see cref="EntitySerializer.CreateDefaultOptions"/> so both serializers read and write the same files.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector2Converter)])]
[JsonSerializable(typeof(AnimatorComponent))]
[JsonSerializable(typeof(BuoyancyZoneComponent))]
[JsonSerializable(typeof(DistanceJointComponent))]
[JsonSerializable(typeof(MotorJointComponent))]
[JsonSerializable(typeof(MouseJointComponent))]
[JsonSerializable(typeof(PrismaticJointComponent))]
[JsonSerializable(typeof(RevoluteJointComponent))]
[JsonSerializable(typeof(WeldJointComponent))]
[JsonSerializable(typeof(WheelJointComponent))]
[JsonSerializable(typeof(KinematicCharacterBody))]
[JsonSerializable(typeof(PhysicsBodyComponent))]
[JsonSerializable(typeof(TransformComponent))]
[JsonSerializable(typeof(AIControllerComponent))]
[JsonSerializable(typeof(AudioListenerComponent))]
[JsonSerializable(typeof(MusicSourceComponent))]
[JsonSerializable(typeof(SoundEffectSourceComponent))]
[JsonSerializable(typeof(PlayerControllerComponent))]
[JsonSerializable(typeof(LifetimeComponent))]
[JsonSerializable(typeof(CameraFollowComponent))]
[JsonSerializable(typeof(CircleShapeComponent))]
[JsonSerializable(typeof(LineShapeComponent))]
[JsonSerializable(typeof(ParticleEmitterComponent))]
[JsonSerializable(typeof(RectangleShapeComponent))]
[JsonSerializable(typeof(SpriteComponent))]
[JsonSerializable(typeof(PositionTweenComponent))]
[JsonSerializable(typeof(TilemapComponent))]
internal sealed partial class BrineComponentContext : JsonSerializerContext;
