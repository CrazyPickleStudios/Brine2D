using System.Diagnostics;
using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Serialization;
using Brine2D.Physics;
using Brine2D.Systems.AI;
using Brine2D.Systems.Rendering;

namespace Brine2D.Tilemap;

public partial class Tilemap
{
    // Where asset paths start, so sprites filled from tiles save a path that works on another machine.
    internal string AssetRoot { get; set; } = AppContext.BaseDirectory;

    /// <summary>
    /// Spawns an entity for each object whose type (called "class" in newer versions of Tiled) is a
    /// spawnable name. Other objects are left for your own code.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each entity is placed at the centre of its object, or at the object's origin for points,
    /// polygons and polylines, with the object's rotation, and takes the object's name if it has one.
    /// A <see cref="TransformComponent"/> is added if the spawnable did not add one.
    /// </para>
    /// <para>
    /// The spawnable decides what the entity is made of. The object fills in what it left empty:
    /// </para>
    /// <list type="bullet">
    /// <item>A <see cref="PhysicsBodyComponent"/> with no shape takes a rectangle, ellipse or polygon
    /// object's shape. An oval becomes a capsule. A dented polygon becomes several shapes on the body.</item>
    /// <item>A <see cref="SpriteComponent"/> with no texture takes a tile object's image, size and
    /// flipping.</item>
    /// <item>An <see cref="AIControllerComponent"/> with no patrol points takes a polyline's.</item>
    /// </list>
    /// <para>
    /// Then a custom property named <c>Component.Property</c>, such as <c>Health.Value</c>, sets that
    /// property on a component the entity has. Names ignore case. An "object" property can set an
    /// <see cref="EntityReference"/> to the entity spawned from that object. One that cannot be set is
    /// skipped with a trace warning.
    /// </para>
    /// <para>
    /// Call this when starting a level, not after loading a saved game: the save already holds the
    /// spawned entities.
    /// </para>
    /// </remarks>
    /// <param name="world">The world to spawn into.</param>
    /// <param name="configure">
    /// Called for each entity with its object, once all are spawned and filled in.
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
        var spawned = new List<(Entity Entity, TilemapObject Object)>();
        var byObjectId = new Dictionary<int, Entity>();

        foreach (var obj in objects)
        {
            if (string.IsNullOrEmpty(obj.Type)) continue;

            if (!SpawnableRegistry.Contains(obj.Type))
            {
                Trace.WriteLine($"[Brine2D] Tiled object {obj.Id} has type '{obj.Type}', which is not a spawnable.");
                continue;
            }

            var entity = world.Spawn(obj.Type, e =>
            {
                if (!string.IsNullOrEmpty(obj.Name))
                    e.Name = obj.Name;

                e.AddComponent<TransformComponent>();
                var transform = e.GetComponent<TransformComponent>()!;
                transform.Position = offset + PositionOf(obj);
                transform.Rotation = float.DegreesToRadians(obj.Rotation);
            });

            spawned.Add((entity, obj));
            byObjectId[obj.Id] = entity;
        }

        // A second pass, so objects can refer to ones that come after them.
        foreach (var (entity, obj) in spawned)
        {
            FillSprite(entity, obj);
            FillPatrol(entity, obj, offset);
            ComponentProperties.Apply(entity, obj.CustomProperties, id => byObjectId.GetValueOrDefault(id));
            FillShape(entity, obj); // After the properties, so the shapes get the body's final settings.
            configure?.Invoke(entity, obj);
        }

        return spawned.ConvertAll(s => s.Entity);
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

    private static void FillShape(Entity entity, TilemapObject obj)
    {
        var body = entity.GetComponent<PhysicsBodyComponent>();
        if (body is null || body.Shape is not null || body.SubShapes.Count > 0) return;

        var (width, height) = (obj.Width, obj.Height);
        var hasSize = width > 0 && height > 0;

        switch (obj.Shape)
        {
            case TilemapObjectShape.Rectangle or TilemapObjectShape.Tile when hasSize:
                body.Shape = new BoxShape(width, height);
                break;

            case TilemapObjectShape.Ellipse when hasSize:
                var radius = MathF.Min(width, height) / 2f;
                var reach = new Vector2(MathF.Max(0, width / 2f - radius), MathF.Max(0, height / 2f - radius));
                body.Shape = reach.Length() < 0.5f ? new CircleShape(radius) : new CapsuleShape(-reach, reach, radius);
                break;

            case TilemapObjectShape.Polygon when obj.Points is { } points:
                var pieces = PolygonSplitter.Split(points.Select(p => new Vector2(p.X, p.Y)).ToList());

                if (pieces is not { Count: > 0 })
                {
                    Trace.TraceWarning($"[Brine2D] Tiled object {obj.Id} was given no shape: its outline crosses itself or has no area.");
                    break;
                }

                // A body needs a main shape; any further pieces are added beside it.
                body.Shape = new PolygonShape(pieces[0]);
                foreach (var piece in pieces.Skip(1))
                    body.AddSubShape(new PolygonShape(piece), body.IsTrigger);
                break;
        }
    }

    private void FillSprite(Entity entity, TilemapObject obj)
    {
        var sprite = entity.GetComponent<SpriteComponent>();
        if (sprite is null || sprite.Texture is not null || !string.IsNullOrEmpty(sprite.TexturePath)) return;
        if (obj.Gid is not { } gid || ResolveTileset(gid) is not { } tileset) return;

        string path;
        int width, height;

        if (tileset.TileImages.TryGetValue(gid, out var image))
        {
            (path, width, height) = (image.Path, image.Width, image.Height);
        }
        else if (!string.IsNullOrEmpty(tileset.ImagePath))
        {
            var source = tileset.GetTileSourceRect(gid);
            (path, width, height) = (tileset.ImagePath, source.width, source.height);
            sprite.SourceRect = new Rectangle(source.x, source.y, source.width, source.height);
        }
        else
        {
            return;
        }

        sprite.TexturePath = AssetPath(path);

        if (width > 0 && height > 0 && obj.Width > 0 && obj.Height > 0)
            sprite.Scale *= new Vector2(obj.Width / width, obj.Height / height);

        sprite.FlipX ^= obj.FlipHorizontal;
        sprite.FlipY ^= obj.FlipVertical;
    }

    // Relative to the asset folder when the file is inside it.
    private string AssetPath(string path)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path)) return path;

        var relative = Path.GetRelativePath(AssetRoot, path);
        return Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal)
            ? path
            : relative.Replace('\\', '/');
    }

    private static void FillPatrol(Entity entity, TilemapObject obj, Vector2 offset)
    {
        var ai = entity.GetComponent<AIControllerComponent>();
        if (ai is null || ai.PatrolPoints.Count > 0 || obj.Shape != TilemapObjectShape.Polyline) return;

        ai.PatrolPoints = [.. obj.GetWorldPoints(offset)];
    }
}
