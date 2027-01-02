using System.Numerics;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.Tilemap;
using TileMapData = Brine2D.Tilemap.Tilemap;

namespace Brine2D.Tests.Tilemap;

public class TilemapSpawningTests : TestBase
{
    public TilemapSpawningTests()
    {
        SpawnableRegistry.Add("crate", entity => entity.AddTag("crate"));
    }

    private static TileMapData Map(params TilemapObject[] objects)
    {
        var map = new TileMapData(16, 16, 10, 10);
        map.ObjectLayers["things"] = [.. objects];
        return map;
    }

    private static TilemapObject Crate(TilemapObjectShape shape = TilemapObjectShape.Rectangle, float rotation = 0) =>
        new() { Type = "crate", X = 10, Y = 20, Width = 4, Height = 8, Shape = shape, Rotation = rotation };

    private Vector2 PositionOf(TilemapObject obj)
    {
        var world = CreateTestWorld();
        var entity = Assert.Single(Map(obj).SpawnObjects(world));
        return entity.GetComponent<TransformComponent>()!.Position;
    }

    private static void Near(Vector2 expected, Vector2 actual)
    {
        Assert.Equal(expected.X, actual.X, 3);
        Assert.Equal(expected.Y, actual.Y, 3);
    }

    [Fact]
    public void Rectangle_IsPlacedAtItsCentre() => Near(new(12, 24), PositionOf(Crate()));

    [Fact]
    public void Rectangle_RotatesAroundItsTopLeft() => Near(new(6, 22), PositionOf(Crate(rotation: 90)));

    // The loader has already moved a tile object's Y to its top edge.
    [Fact]
    public void TileObject_RotatesAroundItsBottomLeft()
    {
        Near(new(12, 24), PositionOf(Crate(TilemapObjectShape.Tile)));
        Near(new(14, 30), PositionOf(Crate(TilemapObjectShape.Tile, rotation: 90)));
    }

    [Fact]
    public void Point_IsPlacedAtItsOrigin() => Near(new(10, 20), PositionOf(Crate(TilemapObjectShape.Point)));

    [Fact]
    public void SpawnedEntity_TakesNameRotationOffsetAndConfiguration()
    {
        var obj = Crate(TilemapObjectShape.Point, rotation: 180);
        obj.Name = "big one";
        obj.CustomProperties["loot"] = "gold";

        var entity = Assert.Single(Map(obj).SpawnObjects(
            CreateTestWorld(),
            (e, o) => e.AddTag(o.CustomProperties["loot"]),
            offset: new Vector2(100, 0)));

        Assert.Equal("big one", entity.Name);
        Assert.Equal("crate", entity.SpawnName);
        Assert.Contains("gold", entity.Tags);
        var transform = entity.GetComponent<TransformComponent>()!;
        Near(new(110, 20), transform.Position);
        Assert.Equal(MathF.PI, transform.Rotation, 3);
    }

    [Fact]
    public void UnknownAndUntypedObjects_AreSkipped_AndLayersCanBeChosen()
    {
        var map = Map(new TilemapObject { Type = "not-registered" }, new TilemapObject(), Crate());
        map.ObjectLayers["other"] = [Crate()];

        Assert.Equal(2, map.SpawnObjects(CreateTestWorld()).Count);
        Assert.Single(map.SpawnObjects(CreateTestWorld(), layer: "other"));
        Assert.Empty(map.SpawnObjects(CreateTestWorld(), layer: "missing"));
    }
}
