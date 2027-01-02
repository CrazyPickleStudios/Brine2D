using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Serialization;

namespace Brine2D.Tests.ECS.Serialization;

public enum Mood { Calm, Angry }

public sealed class Stats
{
    public int Level { get; set; } = 1;
    public string Title { get; init; } = "none";
}

public class CharacterBase : Component
{
    public float Health { get; set; } = 100f;
}

public sealed class HeroComponent : CharacterBase
{
    public Mood Mood { get; set; }
    public int? Ammo { get; set; }
    public Stats? Stats { get; set; }
    public List<Vector2>? Path { get; set; }
    public Color[]? Palette { get; set; }
    public Rectangle Bounds { get; set; }
    public double Limit { get; set; }

    [JsonPropertyName("nick")]
    public string Nickname { get; set; } = string.Empty;

    [JsonIgnore]
    public Action? OnDeath { get; set; }

    [JsonInclude]
    internal int Secret { get; set; }
}

public class GeneratedSerializerTests : TestBase
{
    // What EntitySerializer used before code generation.
    private static JsonSerializerOptions ReflectionOptions()
    {
        var options = EntitySerializer.CreateDefaultOptions();
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        return options;
    }

    public static TheoryData<Type> EngineComponents()
    {
        var data = new TheoryData<Type>();
        foreach (var type in typeof(Component).Assembly.GetTypes()
                     .Where(t => !t.IsAbstract && typeof(Component).IsAssignableFrom(t)))
            data.Add(type);
        return data;
    }

    private static object? Different(Type type, object? current)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(float)) return current is 0.5f ? 0.25f : 0.5f;
        if (type == typeof(int)) return current is 3 ? 2 : 3;
        if (type == typeof(bool)) return current is not true;
        if (type == typeof(string)) return "changed";
        if (type == typeof(ulong)) return 6UL;
        if (type == typeof(long)) return 12L;
        if (type == typeof(double)) return 3.5;
        if (type == typeof(byte)) return (byte)7;
        if (type == typeof(Vector2)) return new Vector2(0.6f, 0.8f);
        if (type == typeof(Color)) return new Color(1, 2, 3, 4);
        if (type == typeof(Rectangle)) return new Rectangle(1, 2, 3, 4);
        if (type == typeof(List<Vector2>)) return new List<Vector2> { Vector2.One };
        if (type == typeof(Color[])) return new[] { Color.Red, Color.Blue };
        if (type.IsEnum) return Enum.GetValues(type).Cast<object>().FirstOrDefault(v => !v.Equals(current));
        return null;
    }

    private static Component Changed(Type type)
    {
        var ctor = type.GetConstructors().OrderBy(c => c.GetParameters().Length).First();
        var component = (Component)ctor.Invoke(new object?[ctor.GetParameters().Length]);

        foreach (var property in type.GetProperties())
        {
            if (property.SetMethod is not { IsPublic: true } || property.GetMethod is null
                || property.Name == nameof(Component.IsEnabled)
                || property.GetCustomAttribute<JsonIgnoreAttribute>() is not null)
                continue;

            if (Different(property.PropertyType, property.GetValue(component)) is not { } value)
                continue;

            // Some setters reject particular combinations; the rest are still compared.
            try { property.SetValue(component, value); }
            catch (TargetInvocationException) { }
        }

        return component;
    }

    [Theory]
    [MemberData(nameof(EngineComponents))]
    public void EveryEngineComponent_HasAGeneratedSerializer(Type type)
    {
        Assert.True(ComponentSerializers.TryGet(type, out _));
    }

    // Existing save files must load, and older engine versions must be able to read new ones.
    [Theory]
    [MemberData(nameof(EngineComponents))]
    public void GeneratedCode_ReadsAndWritesTheSameFormatAsReflection(Type type)
    {
        var options = ReflectionOptions();
        var json = new ComponentJson(EntitySerializer.CreateDefaultOptions(), []);
        var component = Changed(type);
        Assert.True(ComponentSerializers.TryGet(type, out var generated));

        var oldData = JsonSerializer.SerializeToElement(component, type, options);
        var newData = generated!.Serialize(component, json);

        var world = CreateTestWorld();
        var fromOld = world.CreateEntity("old");
        generated.Restore(fromOld, oldData, json);
        world.Flush();

        var expected = JsonSerializer.Serialize(oldData.Deserialize(type, options), type, options);
        Assert.Equal(expected, JsonSerializer.Serialize(fromOld.GetAllComponents().Single(c => c.GetType() == type), type, options)
            .Replace("\r\n", "\n"), ignoreLineEndingDifferences: true);
        Assert.Equal(expected, JsonSerializer.Serialize(newData.Deserialize(type, options), type, options));
    }

    private T RoundTrip<T>(T component, EntitySerializer? serializer = null) where T : Component
    {
        serializer ??= new EntitySerializer();
        var world = CreateTestWorld();
        var entity = world.CreateEntity("e");
        entity.AddComponent(component);
        world.Flush();

        var target = CreateTestWorld();
        var restored = serializer.RestoreEntity(target, serializer.CreateSnapshot(entity));
        target.Flush();
        return Assert.IsType<T>(Assert.Single(restored.GetAllComponents()));
    }

    [Fact]
    public void SubEmitterForces_AreSaved()
    {
        var emitter = RoundTrip(new Brine2D.Systems.Rendering.ParticleEmitterComponent
        {
            DeathSubEmitters = [new() { Forces = [new Brine2D.Systems.Rendering.DirectionalWind()] }]
        });

        Assert.IsType<Brine2D.Systems.Rendering.DirectionalWind>(Assert.Single(emitter.DeathSubEmitters![0].Forces!));
    }

    [Fact]
    public void GameComponent_IsSavedWithoutRegistration()
    {
        Assert.True(ComponentSerializers.TryGet(typeof(HeroComponent), out _));

        var hero = RoundTrip(new HeroComponent
        {
            Health = 55f,
            Mood = Mood.Angry,
            Ammo = 9,
            Stats = new Stats { Level = 4, Title = "sir" },
            Path = [new Vector2(1, 2)],
            Palette = [Color.Red],
            Bounds = new Rectangle(1, 2, 3, 4),
            Limit = double.PositiveInfinity,
            Nickname = "ace",
            Secret = 42
        });

        Assert.Equal(55f, hero.Health);
        Assert.Equal(Mood.Angry, hero.Mood);
        Assert.Equal(9, hero.Ammo);
        Assert.Equal(4, hero.Stats!.Level);
        Assert.Equal("sir", hero.Stats.Title);
        Assert.Equal([new Vector2(1, 2)], hero.Path);
        Assert.Equal([Color.Red], hero.Palette);
        Assert.Equal(new Rectangle(1, 2, 3, 4), hero.Bounds);
        Assert.Equal(double.PositiveInfinity, hero.Limit);
        Assert.Equal("ace", hero.Nickname);
        Assert.Equal(42, hero.Secret);
    }

    private sealed class ShiftedVector : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString()!.Split(';');
            return new Vector2(float.Parse(text[0]), float.Parse(text[1]));
        }

        public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
            => writer.WriteStringValue($"{value.X};{value.Y}");
    }

    [Fact]
    public void RegisteredConverter_IsUsedByGeneratedCode()
    {
        var serializer = new EntitySerializer();
        serializer.RegisterConverter(new ShiftedVector());

        var hero = RoundTrip(new HeroComponent { Path = [new Vector2(3, 4)] }, serializer);

        Assert.Equal([new Vector2(3, 4)], hero.Path);
    }
}
