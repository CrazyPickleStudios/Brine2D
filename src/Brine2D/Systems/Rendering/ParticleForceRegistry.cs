using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Brine2D.Systems.Rendering;

/// <summary>
/// Lets your own <see cref="IParticleForce"/> types be saved in entity snapshots. The built-in forces
/// are already registered. Register each of yours once, at startup, before saving or loading.
/// </summary>
/// <example>
/// <code>
/// // [JsonSerializable(typeof(VortexForce))]
/// // internal partial class MyGameContext : JsonSerializerContext;
///
/// ParticleForceRegistry.Register("vortex", MyGameContext.Default.VortexForce);
/// </code>
/// </example>
public static class ParticleForceRegistry
{
    private sealed record Entry(
        string Name,
        Type Type,
        Func<IParticleForce, JsonElement> Serialize,
        Func<JsonElement, IParticleForce?> Deserialize);

    private static readonly ConcurrentDictionary<string, Entry> _byName = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<Type, Entry> _byType = new();

    /// <summary>
    /// Registers a force type under a name that is written to save files, so keep the name the same
    /// between versions of your game.
    /// </summary>
    /// <param name="name">A name unique among forces. <c>pointAttractor</c> and <c>directionalWind</c> are taken.</param>
    /// <param name="typeInfo">Source-generated metadata for the force type.</param>
    /// <exception cref="ArgumentException">The name belongs to another type.</exception>
    public static void Register<T>(string name, JsonTypeInfo<T> typeInfo) where T : IParticleForce
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(typeInfo);

        if (name is ParticleForceListJsonConverter.PointAttractorName or ParticleForceListJsonConverter.DirectionalWindName)
            throw new ArgumentException($"'{name}' is the name of a built-in force.", nameof(name));

        var entry = new Entry(
            name,
            typeof(T),
            force => JsonSerializer.SerializeToElement((T)force, typeInfo),
            element => element.Deserialize(typeInfo));

        if (_byName.GetOrAdd(name, entry).Type != typeof(T))
            throw new ArgumentException($"'{name}' is already registered for another force type.", nameof(name));

        _byName[name] = entry;
        _byType[typeof(T)] = entry;
    }

    internal static bool TrySerialize(IParticleForce force, out string name, out JsonElement data)
    {
        if (_byType.TryGetValue(force.GetType(), out var entry))
        {
            name = entry.Name;
            data = entry.Serialize(force);
            return true;
        }

        name = string.Empty;
        data = default;
        return false;
    }

    internal static IParticleForce? Deserialize(string name, JsonElement data)
        => _byName.TryGetValue(name, out var entry) ? entry.Deserialize(data) : null;
}
