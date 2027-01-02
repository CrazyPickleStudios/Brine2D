using System.Numerics;
using System.Text.Json;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Serialization;
using Brine2D.Physics;
using Brine2D.Systems.AI;
using Brine2D.Systems.Rendering;
using Brine2D.Tilemap;
using TileMapData = Brine2D.Tilemap.Tilemap;

namespace Brine2D.Tests.Tilemap;

public class TiledDoor : Component
{
    public bool Open { get; set; }
}

public class TiledSwitch : Component
{
    public EntityReference Door { get; set; }
    public List<EntityReference> Others { get; set; } = new();
}

public sealed class TiledFeatureTests : TestBase, IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("brine-tiled-").FullName;

    public TiledFeatureTests()
    {
        SpawnableRegistry.Add("door", e => e.AddComponent<TiledDoor>());
        SpawnableRegistry.Add("switch", e => e.AddComponent<TiledSwitch>());
        SpawnableRegistry.Add("solid", e => e.AddComponent<PhysicsBodyComponent>());
        SpawnableRegistry.Add("picture", e => e.AddComponent<SpriteComponent>());
        SpawnableRegistry.Add("guard", e => e.AddComponent<AIControllerComponent>());
        SpawnableRegistry.Add("valued", e => e.AddComponent<TiledValuesComponent>());
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void WriteFile(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private Task<TileMapData> LoadMap(string objects)
    {
        WriteFile("map.tmj", $$"""
            {"orientation":"orthogonal","width":4,"height":4,"tilewidth":32,"tileheight":32,
             "tilesets":[{"firstgid":1,"source":"other.tsj"},{"firstgid":5,"source":"tiles.tsj"}],
             "layers":[{"type":"group","name":"g","layers":[{"type":"objectgroup","name":"o","objects":[{{objects}}]}]}]}
            """);
        WriteFile("other.tsj", """{"name":"other","tilewidth":32,"tileheight":32,"columns":2,"tilecount":4,"image":"other.png"}""");
        WriteFile("tiles.tsj", """
            {"name":"tiles","tilewidth":32,"tileheight":32,"columns":2,"tilecount":4,"image":"art/tiles.png",
             "tiles":[{"id":1,"type":"valued","properties":[
                {"name":"TiledValuesComponent.Health","type":"int","value":7},
                {"name":"TiledValuesComponent.Line","type":"string","value":"from tile"}]}]}
            """);

        var loader = new TmjLoader(assetOptions: new Brine2D.Assets.AssetOptions { BasePath = _folder });
        return loader.LoadAsync(Path.Combine(_folder, "map.tmj"));
    }

    private static TilemapObject Obj(int id, string type, TilemapObjectShape shape = TilemapObjectShape.Rectangle) =>
        new() { Id = id, Type = type, Shape = shape };

    private static TileMapData Map(params TilemapObject[] objects)
    {
        var map = new TileMapData(16, 16, 10, 10);
        map.ObjectLayers["things"] = [.. objects];
        return map;
    }

    [Fact]
    public async Task TileObject_TakesItsTilesClassAndProperties_UnlessItSetsItsOwn()
    {
        var map = await LoadMap("""
            {"id":1,"gid":6,"x":0,"y":32,"width":32,"height":32},
            {"id":2,"gid":6,"x":0,"y":32,"width":32,"height":32,
             "properties":[{"name":"TiledValuesComponent.Health","type":"int","value":9}]},
            {"id":3,"gid":6,"type":"door","x":0,"y":32,"width":32,"height":32}
            """);

        var objects = map.GetObjects("o");

        Assert.Equal(["valued", "valued", "door"], objects.Select(o => o.Type));
        Assert.Equal("7", objects[0].CustomProperties["TiledValuesComponent.Health"]);
        Assert.Equal("9", objects[1].CustomProperties["TiledValuesComponent.Health"]);
        Assert.Equal("from tile", objects[1].CustomProperties["TiledValuesComponent.Line"]);
    }

    [Fact]
    public async Task TemplateObject_IsFilledFromItsTemplate_WithTheCopysChanges()
    {
        // Templates number tiles within their own tileset, and paths are relative to the template.
        WriteFile("templates/crate.tj", """
            {"type":"template",
             "tileset":{"firstgid":1,"source":"../tiles.tsj"},
             "object":{"name":"crate","type":"door","gid":2147483650,"width":32,"height":32,"rotation":45,
                "properties":[{"name":"a","type":"string","value":"template"},{"name":"b","type":"string","value":"template"}]}}
            """);

        var map = await LoadMap("""
            {"id":4,"template":"templates/crate.tj","x":10,"y":42},
            {"id":5,"template":"templates/crate.tj","x":0,"y":32,"rotation":0,"name":"mine",
             "properties":[{"name":"b","type":"string","value":"copy"}]}
            """);

        var first = map.GetObjects("o")[0];
        Assert.Equal((4, "crate", "door", 45f), (first.Id, first.Name, first.Type, first.Rotation));
        Assert.Equal((10f, 10f), (first.X, first.Y));
        Assert.Equal(6, first.Gid);
        Assert.True(first.FlipHorizontal);
        Assert.Equal("template", first.CustomProperties["b"]);

        var second = map.GetObjects("o")[1];
        Assert.Equal(("mine", 0f), (second.Name, second.Rotation));
        Assert.Equal("template", second.CustomProperties["a"]);
        Assert.Equal("copy", second.CustomProperties["b"]);
    }

    [Fact]
    public async Task TemplateSavedAsXml_SaysWhatToDo()
    {
        var error = await Assert.ThrowsAsync<NotSupportedException>(
            () => LoadMap("""{"id":1,"template":"crate.tx","x":0,"y":0}"""));

        Assert.Contains(".tj", error.Message);
    }

    [Fact]
    public async Task TileObject_FillsAnEmptySprite_WithARelativePath()
    {
        var map = await LoadMap("""{"id":1,"gid":1073741832,"type":"picture","x":0,"y":32,"width":64,"height":16}""");

        var sprite = Assert.Single(map.SpawnObjects(CreateTestWorld())).GetComponent<SpriteComponent>()!;

        Assert.Equal("art/tiles.png", sprite.TexturePath);
        Assert.Equal(new Rectangle(32, 32, 32, 32), sprite.SourceRect);
        Assert.Equal(new Vector2(2, 0.5f), sprite.Scale);
        Assert.False(sprite.FlipX);
        Assert.True(sprite.FlipY);
    }

    [Fact]
    public void SpriteWithATexture_IsLeftAlone()
    {
        SpawnableRegistry.Add("drawn", e => e.AddComponent<SpriteComponent>(s => s.TexturePath = "mine.png"));
        var map = Map(new TilemapObject { Id = 1, Type = "drawn", Shape = TilemapObjectShape.Tile, Gid = 1, Width = 16, Height = 16 });
        map.AddTileset(new Tileset { FirstGid = 1, Columns = 1, TileWidth = 16, TileHeight = 16, ImagePath = "t.png" });

        var sprite = Assert.Single(map.SpawnObjects(CreateTestWorld())).GetComponent<SpriteComponent>()!;

        Assert.Equal("mine.png", sprite.TexturePath);
        Assert.Null(sprite.SourceRect);
    }

    private ShapeDefinition? ShapeOf(TilemapObject obj)
    {
        var entity = Assert.Single(Map(obj).SpawnObjects(CreateTestWorld()));
        return entity.GetComponent<PhysicsBodyComponent>()!.Shape;
    }

    [Fact]
    public void ObjectShape_FillsAnEmptyPhysicsBody()
    {
        var box = Obj(1, "solid");
        (box.Width, box.Height) = (30, 10);
        Assert.Equal(new BoxShape(30, 10), ShapeOf(box));

        var circle = Obj(1, "solid", TilemapObjectShape.Ellipse);
        (circle.Width, circle.Height) = (20, 20);
        Assert.Equal(new CircleShape(10), ShapeOf(circle));

        var oval = Obj(1, "solid", TilemapObjectShape.Ellipse);
        (oval.Width, oval.Height) = (30, 10);
        Assert.Equal(new CapsuleShape(new(-10, 0), new(10, 0), 5), ShapeOf(oval));

        var triangle = Obj(1, "solid", TilemapObjectShape.Polygon);
        triangle.Points = [(0, 0), (10, 0), (0, 10)];
        Assert.Equal(3, Assert.IsType<PolygonShape>(ShapeOf(triangle)).Vertices.Count);

        var dented = Obj(1, "solid", TilemapObjectShape.Polygon);
        dented.Points = [(0, 0), (10, 0), (2, 2), (0, 10)];
        var body = Assert.Single(Map(dented).SpawnObjects(CreateTestWorld())).GetComponent<PhysicsBodyComponent>()!;
        Assert.IsType<PolygonShape>(body.Shape);
        Assert.IsType<PolygonShape>(Assert.Single(body.SubShapes).Definition);

        var crossed = Obj(1, "solid", TilemapObjectShape.Polygon);
        crossed.Points = [(0, 0), (10, 10), (10, 0), (0, 10)];
        Assert.Null(ShapeOf(crossed));

        Assert.Null(ShapeOf(Obj(1, "solid", TilemapObjectShape.Point)));
    }

    [Fact]
    public void Polyline_FillsPatrolPoints_InWorldPositions()
    {
        var path = Obj(1, "guard", TilemapObjectShape.Polyline);
        (path.X, path.Y, path.Rotation, path.Points) = (100, 50, 90, [(0, 0), (10, 0)]);

        var ai = Assert.Single(Map(path).SpawnObjects(CreateTestWorld(), offset: new(1, 2)))
            .GetComponent<AIControllerComponent>()!;

        Assert.Equal(2, ai.PatrolPoints.Count);
        Assert.Equal(101, ai.PatrolPoints[1].X, 3);
        Assert.Equal(62, ai.PatrolPoints[1].Y, 3);
    }

    [Fact]
    public void ObjectProperty_RefersToTheSpawnedEntity_EvenOneListedLater()
    {
        var source = Obj(1, "switch");
        source.CustomProperties["TiledSwitch.Door"] = "2";
        var world = CreateTestWorld();

        var spawned = Map(source, Obj(2, "door")).SpawnObjects(world);

        var link = spawned[0].GetComponent<TiledSwitch>()!.Door;
        Assert.Same(spawned[1], link.Find(world));
    }

    [Fact]
    public void ObjectProperty_ForSomethingNotSpawned_LeavesTheReferenceEmpty()
    {
        var source = Obj(1, "switch");
        source.CustomProperties["TiledSwitch.Door"] = "99";

        var entity = Assert.Single(Map(source).SpawnObjects(CreateTestWorld()));

        Assert.Equal(default, entity.GetComponent<TiledSwitch>()!.Door);
    }

    [Fact]
    public async Task References_FollowTheirTargets_WhenAWorldIsLoaded()
    {
        var world = CreateTestWorld();
        var source = world.Spawn("switch");
        var door = world.Spawn("door");
        var gone = world.CreateEntity("never saved");
        door.Name = "the door";
        var component = source.GetComponent<TiledSwitch>()!;
        component.Door = door;
        component.Others = [door, gone, null];
        world.Flush();

        var serializer = new EntitySerializer();
        var snapshot = serializer.CreateWorldSnapshot(world);
        snapshot.Entities.RemoveAll(e => e.Name == "never saved");
        var file = Path.Combine(_folder, "save.json");
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(snapshot));

        // A different world, so the ids cannot match by chance.
        var loaded = CreateTestWorld();
        serializer.RestoreWorldFromSnapshot(loaded, await serializer.LoadWorldAsync(file));
        loaded.Flush();

        var restored = loaded.Entities.Select(e => e.GetComponent<TiledSwitch>()).Single(c => c is not null)!;
        var target = restored.Door.Find(loaded);
        Assert.Equal("the door", target?.Name);
        Assert.NotEqual(door.Id, target!.Id);
        Assert.Equal([restored.Door, default, default], restored.Others);
    }

    [Fact]
    public void Export_DescribesSpawnablesForTiled()
    {
        var path = Path.Combine(_folder, "types.json");
        var world = CreateTestWorld();

        TiledTypes.Export(world, path);
        world.Flush();

        Assert.Empty(world.Entities);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var types = document.RootElement.EnumerateArray().ToDictionary(t => t.GetProperty("name").GetString()!);

        var members = types["valued"].GetProperty("members").EnumerateArray()
            .ToDictionary(m => m.GetProperty("name").GetString()!);

        string Type(string name) => members["TiledValuesComponent." + name].GetProperty("type").GetString()!;
        Assert.DoesNotContain("TiledValuesComponent.IsEnabled", members.Keys);
        Assert.Equal("float", Type("Speed"));
        Assert.Equal("int", Type("Health"));
        Assert.Equal("bool", Type("Boss"));
        Assert.Equal("string", Type("Nickname"));
        Assert.Equal("int", Type("Gold"));
        Assert.Equal("color", Type("Tint"));
        Assert.Equal("#ffffffff", members["TiledValuesComponent.Tint"].GetProperty("value").GetString());
        Assert.Equal("class", Type("Home"));
        Assert.Equal("TiledMood", members["TiledValuesComponent.Mood"].GetProperty("propertyType").GetString());
        Assert.Equal(["Calm", "Angry"], types["TiledMood"].GetProperty("values").EnumerateArray().Select(v => v.GetString()));
        Assert.True(types.ContainsKey("Vector2"));
        Assert.Contains("object", types["switch"].GetProperty("members").EnumerateArray().Select(m => m.GetProperty("type").GetString()));
        Assert.Equal(types.Count, types.Values.Select(t => t.GetProperty("id").GetInt32()).Distinct().Count());
    }
}
