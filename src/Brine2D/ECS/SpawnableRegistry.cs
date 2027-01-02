using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Brine2D.ECS;

/// <summary>
/// The names that can be spawned. Methods marked <see cref="SpawnableAttribute"/> are added when the
/// game is built; use <see cref="Add"/> for names only known at run time, such as modded content.
/// </summary>
public static class SpawnableRegistry
{
    private static readonly ConcurrentDictionary<string, Action<Entity, IServiceProvider>> _spawnables = new(StringComparer.Ordinal);

    /// <summary>Adds a spawnable, replacing any with the same name.</summary>
    public static void Add(string name, Action<Entity> setUp)
    {
        ArgumentNullException.ThrowIfNull(setUp);
        Add(name, (entity, _) => setUp(entity));
    }

    /// <summary>Adds a spawnable that needs services, replacing any with the same name.</summary>
    public static void Add(string name, Action<Entity, IServiceProvider> setUp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(setUp);
        _spawnables[name] = setUp;
    }

    /// <summary>Whether a name can be spawned.</summary>
    public static bool Contains(string name) => _spawnables.ContainsKey(name);

    internal static IEnumerable<string> Names => _spawnables.Keys;

    internal static bool TryGet(string name, [NotNullWhen(true)] out Action<Entity, IServiceProvider>? setUp)
        => _spawnables.TryGetValue(name, out setUp);
}
