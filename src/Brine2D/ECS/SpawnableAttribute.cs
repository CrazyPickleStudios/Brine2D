namespace Brine2D.ECS;

/// <summary>
/// Marks a method that sets up a kind of entity, so it can be spawned by name with
/// <see cref="IEntityWorld.Spawn"/> and rebuilt when a saved game is loaded.
/// </summary>
/// <remarks>
/// The method must be static, public or internal, and return nothing. Its first parameter is the new
/// <see cref="Entity"/>; any further parameters are taken from the scene's services. A constant for
/// the name is generated in <c>Spawnables</c>.
/// </remarks>
/// <example>
/// <code>
/// [Spawnable("goblin")]
/// internal static void Goblin(Entity e, GameAssets assets)
/// {
///     e.AddComponent&lt;TransformComponent&gt;();
///     e.AddComponent&lt;SpriteComponent&gt;(s => s.Texture = assets.Goblin);
///     e.AddBehavior&lt;ChaseBehavior&gt;();
/// }
///
/// var enemy = World.Spawn(Spawnables.Goblin);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class SpawnableAttribute(string name) : Attribute
{
    /// <summary>The name to spawn by. It is written to save files, so keep it the same between versions.</summary>
    public string Name { get; } = name;
}
