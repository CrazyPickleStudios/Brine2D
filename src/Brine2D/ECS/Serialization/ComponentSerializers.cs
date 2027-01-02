using System.Buffers;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;

namespace Brine2D.ECS.Serialization;

/// <summary>
/// The save and load code for each component type. Filled in by the generated code when an assembly
/// loads; not intended to be used directly.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ComponentSerializers
{
    internal sealed record Entry(
        string Name,
        Func<Component, ComponentJson, JsonElement> Serialize,
        Func<JsonElement, ComponentJson, Component> Deserialize,
        Action<Entity, Component> Attach,
        Action<Component, JsonElement, ComponentJson> Apply,
        Action<Entity> Remove,
        IReadOnlyList<string> Properties,
        IReadOnlyList<Type> PropertyTypes)
    {
        public void Restore(Entity entity, JsonElement data, ComponentJson json) => Attach(entity, Deserialize(data, json));
    }

    private static readonly ConcurrentDictionary<Type, Entry> _byType = new();
    private static readonly ConcurrentDictionary<string, Entry> _byName = new(StringComparer.Ordinal);

    /// <summary>Registers the save and load code for a component type.</summary>
    public static void Register<T>(
        Action<Utf8JsonWriter, T, ComponentJson> write,
        Func<JsonElement, ComponentJson, T> read,
        Action<T, JsonElement, ComponentJson> apply,
        IReadOnlyList<string> properties,
        IReadOnlyList<Type> propertyTypes) where T : Component
    {
        var name = typeof(T).FullName ?? typeof(T).Name;

        var entry = new Entry(
            name,
            (component, json) =>
            {
                var buffer = new ArrayBufferWriter<byte>();
                using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
                    write(writer, (T)component, json);

                var reader = new Utf8JsonReader(buffer.WrittenSpan);
                return JsonElement.ParseValue(ref reader);
            },
            read,
            static (entity, component) => entity.AddComponent((T)component),
            (component, data, json) => apply((T)component, data, json),
            static entity => entity.RemoveComponent<T>(),
            properties,
            propertyTypes);

        _byType[typeof(T)] = entry;
        _byName[name] = entry;
    }

    internal static IEnumerable<Entry> In(Assembly assembly)
        => _byType.Where(pair => pair.Key.Assembly == assembly).Select(pair => pair.Value);

    internal static bool TryGet(Type type, out Entry? entry) => _byType.TryGetValue(type, out entry);

    internal static bool TryGet(string name, out Entry? entry) => _byName.TryGetValue(name, out entry);
}
