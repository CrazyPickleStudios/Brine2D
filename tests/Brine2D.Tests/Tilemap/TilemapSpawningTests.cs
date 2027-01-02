using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.Tilemap;
using TileMapData = Brine2D.Tilemap.Tilemap;

namespace Brine2D.Tests.Tilemap;

public enum TiledMood { Calm, Angry }

public class TiledSettings
{
    public int Min { get; set; } = 1;
    public int Max { get; set; } = 10;
}

public class TiledValuesComponent : Component
{
    public float Speed { get; set; } = 1;
    public int Health { get; set; } = 100;
    public bool Boss { get; set; }
    public string Line { get; set; } = "";
    public string? Nickname { get; set; }
    public int? Gold { get; set; }
    public TiledMood Mood { get; set; }
    public Color Tint { get; set; } = Color.White;
    public Vector2 Home { get; set; } = new(1, 2);
    public TiledSettings Range { get; set; } = new();
}

public class TilemapSpawningTests : TestBase
{
    public TilemapSpawningTests()
    {
        SpawnableRegistry.Add("crate", entity => entity.AddTag("crate"));
        SpawnableRegistry.Add("valued", entity => entity.AddComponent<TiledValuesComponent>());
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

    private TiledValuesComponent Valued(params (string Name, string Value)[] properties)
    {
        var obj = new TilemapObject { Type = "valued" };
        foreach (var (name, value) in properties) obj.CustomProperties[name] = value;

        var entity = Assert.Single(Map(obj).SpawnObjects(CreateTestWorld()));
        return entity.GetComponent<TiledValuesComponent>()!;
    }

    // Values are written as the Tiled loader stores them.
    [Fact]
    public void CustomProperties_SetComponentValues()
    {
        var values = Valued(
            ("TiledValuesComponent.Speed", "2.5"),
            ("tiledvaluescomponent.health", "40"),
            ("TiledValuesComponent.Boss", "True"),
            ("TiledValuesComponent.Line", "123"),
            ("TiledValuesComponent.Nickname", "True"),
            ("TiledValuesComponent.Gold", "7"),
            ("TiledValuesComponent.Mood", "angry"),
            ("TiledValuesComponent.Tint", "#80ff0000"),
            ("TiledValuesComponent.Home", """{"x":5}"""),
            ("TiledValuesComponent.Range", """{"Max":20}"""));

        Assert.Equal(2.5f, values.Speed);
        Assert.Equal(40, values.Health);
        Assert.True(values.Boss);
        Assert.Equal("123", values.Line);
        Assert.Equal("True", values.Nickname);
        Assert.Equal(7, values.Gold);
        Assert.Equal(TiledMood.Angry, values.Mood);
        Assert.Equal(new Color(255, 0, 0, 128), values.Tint);
        Assert.Equal(new Vector2(5, 2), values.Home);
        Assert.Equal(1, values.Range.Min);
        Assert.Equal(20, values.Range.Max);
    }

    [Fact]
    public void CustomProperties_CanMoveTheTransform()
    {
        var obj = new TilemapObject { Type = "crate" };
        obj.CustomProperties["TransformComponent.Rotation"] = "1.5";

        var entity = Assert.Single(Map(obj).SpawnObjects(CreateTestWorld()));

        Assert.Equal(1.5f, entity.GetComponent<TransformComponent>()!.Rotation, 3);
    }

    [Fact]
    public void CustomProperties_ThatDoNotFit_AreIgnored()
    {
        var values = Valued(
            ("TiledValuesComponent.Health", "lots"),
            ("TiledValuesComponent.Speed", ""),
            ("TiledValuesComponent.Nope", "1"),
            ("Missing.Health", "1"),
            ("dialogue", "hello"));

        Assert.Equal(100, values.Health);
        Assert.Equal(1, values.Speed);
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
