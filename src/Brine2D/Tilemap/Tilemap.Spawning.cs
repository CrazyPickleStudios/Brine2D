using System.Diagnostics;
using System.Numerics;
using Brine2D.ECS;
using Brine2D.ECS.Serialization;
using Brine2D.ECS.Components;

namespace Brine2D.Tilemap;

public partial class Tilemap
{
    /// <summary>
    /// Spawns an entity for each object whose type (called "class" in newer versions of Tiled) is a
    /// spawnable name. Other objects are left for your own code.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each entity is placed at the centre of its object, or at the object's origin for points and
    /// polygons, with the object's rotation, and takes the object's name if it has one. A
    /// <see cref="TransformComponent"/> is added if the spawnable did not add one.
    /// </para>
    /// <para>
    /// A custom property named <c>Component.Property</c>, such as <c>EnemyComponent.Speed</c>, sets
    /// that property on a component the entity has. Names ignore case. One that cannot be set is
    /// skipped with a trace warning.
    /// </para>
    /// <para>
    /// Call this when starting a level, not after loading a saved game: the save already holds the
    /// spawned entities.
    /// </para>
    /// </remarks>
    /// <param name="world">The world to spawn into.</param>
    /// <param name="configure">
    /// Called for each entity with its object after its properties are set, for anything else such as
    /// the object's size.
    /// </param>
    /// <param name="layer">The object layer to spawn from, or null for all of them.</param>
    /// <param name="offset">Where the map's top-left corner is in the world.</param>
    /// <returns>The spawned entities.</returns>
    public IReadOnlyList<Entity> SpawnObjects(
        IEntityWorld world,
        Action<Entity, TilemapObject>? configure = null,
        string? layer = null,
        Vector2 offset = default)
    {
        ArgumentNullException.ThrowIfNull(world);

        var objects = layer is null ? ObjectLayers.Values.SelectMany(o => o) : GetObjects(layer);
        var spawned = new List<Entity>();

        foreach (var obj in objects)
        {
            if (string.IsNullOrEmpty(obj.Type)) continue;

            if (!SpawnableRegistry.Contains(obj.Type))
            {
                Trace.WriteLine($"[Brine2D] Tiled object {obj.Id} has type '{obj.Type}', which is not a spawnable.");
                continue;
            }

            spawned.Add(world.Spawn(obj.Type, entity =>
            {
                if (!string.IsNullOrEmpty(obj.Name))
                    entity.Name = obj.Name;

                entity.AddComponent<TransformComponent>();
                var transform = entity.GetComponent<TransformComponent>()!;
                transform.Position = offset + PositionOf(obj);
                transform.Rotation = float.DegreesToRadians(obj.Rotation);

                ComponentProperties.Apply(entity, obj.CustomProperties);
                configure?.Invoke(entity, obj);
            }));
        }

        return spawned;
    }

    // Tiled measures from a corner and rotates around it; entities are placed by their centre.
    private static Vector2 PositionOf(TilemapObject obj)
    {
        var origin = new Vector2(obj.X, obj.Y);

        if (obj.Shape is TilemapObjectShape.Point or TilemapObjectShape.Polygon or TilemapObjectShape.Polyline)
            return origin;

        // Tile objects pivot on their bottom-left corner, everything else on the top-left.
        var isTile = obj.Shape == TilemapObjectShape.Tile;
        var pivot = isTile ? origin + new Vector2(0, obj.Height) : origin;
        var toCentre = new Vector2(obj.Width / 2f, isTile ? -obj.Height / 2f : obj.Height / 2f);

        return pivot + Vector2.Transform(toCentre, Matrix3x2.CreateRotation(float.DegreesToRadians(obj.Rotation)));
    }
}
