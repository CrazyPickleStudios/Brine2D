using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Serialization;

namespace Brine2D.Tilemap;

/// <summary>
/// Describes your spawnables to Tiled, so their names and properties can be picked from lists there.
/// </summary>
public static class TiledTypes
{
    /// <summary>
    /// Writes a file of custom types: a class for each spawnable, listing the properties of its
    /// components with their default values. In Tiled, open View &gt; Custom Types Editor and import it.
    /// </summary>
    /// <remarks>
    /// Each spawnable is spawned into <paramref name="world"/> to see what it is made of, then
    /// destroyed. Run this from a tool or debug command, not during play. Export again after changing
    /// your components.
    /// </remarks>
    /// <param name="world">A world whose services the spawnables can use.</param>
    /// <param name="path">The file to write.</param>
    public static void Export(IEntityWorld world, string path)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var json = new ComponentJson(EntitySerializer.CreateDefaultOptions(), []);
        var enums = new Dictionary<Type, string>();
        var classes = new List<(string Name, List<Member> Members)>();

        foreach (var name in SpawnableRegistry.Names.Order(StringComparer.Ordinal))
        {
            Entity entity;
            try
            {
                entity = world.Spawn(name);
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"[Brine2D] Spawnable '{name}' was left out of the Tiled types: {ex.Message}");
                continue;
            }

            try
            {
                classes.Add((name, Describe(entity, json, enums)));
            }
            finally
            {
                entity.Destroy();
            }
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        using var stream = File.Create(path);
        Write(stream, classes, enums);
    }

    private sealed record Member(string Name, string Type, string? CustomType, object Value);

    private static List<Member> Describe(Entity entity, ComponentJson json, Dictionary<Type, string> enums)
    {
        var members = new List<Member>();

        foreach (var component in entity.GetAllComponents().OrderBy(c => c.GetType().Name, StringComparer.Ordinal))
        {
            // The map sets the transform.
            if (component is TransformComponent || !ComponentSerializers.TryGet(component.GetType(), out var entry))
                continue;

            var values = entry!.Serialize(component, json);

            for (var i = 0; i < entry.Properties.Count; i++)
            {
                var property = entry.Properties[i];

                // On every component, so it would only clutter the list. It can still be typed in.
                if (property == "isEnabled") continue;

                var type = Nullable.GetUnderlyingType(entry.PropertyTypes[i]) ?? entry.PropertyTypes[i];
                JsonElement? value = values.TryGetProperty(property, out var found) ? found : null;
                var name = $"{component.GetType().Name}.{char.ToUpperInvariant(property[0])}{property[1..]}";

                if (Describe(name, type, value, enums) is { } member)
                    members.Add(member);
            }
        }

        return members;
    }

    // Null for types Tiled has no way to edit.
    private static Member? Describe(string name, Type type, JsonElement? value, Dictionary<Type, string> enums)
    {
        if (type == typeof(bool))
            return new(name, "bool", null, value?.ValueKind == JsonValueKind.True);

        if (type == typeof(string))
            return new(name, "string", null, value?.GetString() ?? string.Empty);

        if (type.IsEnum)
        {
            if (!enums.TryGetValue(type, out var enumName))
                enums[type] = enumName = enums.ContainsValue(type.Name) ? type.FullName ?? type.Name : type.Name;

            return new(name, "string", enumName, value?.GetString() ?? string.Empty);
        }

        if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
            return new(name, "float", null, value is { ValueKind: JsonValueKind.Number } number ? number.GetDouble() : 0d);

        if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte)
            || type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte))
            return new(name, "int", null, value is { ValueKind: JsonValueKind.Number } number ? number.GetDecimal() : 0m);

        if (type == typeof(Color))
        {
            byte Part(string part) => value!.Value.GetProperty(part).GetByte();
            var color = value is null ? "" : $"#{Part("a"):x2}{Part("r"):x2}{Part("g"):x2}{Part("b"):x2}";
            return new(name, "color", null, color);
        }

        if (type == typeof(Vector2))
        {
            float Axis(string axis) => value is { } v ? ComponentJson.ReadSingle(v.GetProperty(axis)) : 0f;
            return new(name, "class", "Vector2", new Vector2(Axis("x"), Axis("y")));
        }

        if (type == typeof(EntityReference))
            return new(name, "object", null, 0m);

        return null;
    }

    private static void Write(Stream stream, List<(string Name, List<Member> Members)> classes, Dictionary<Type, string> enums)
    {
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        var id = 0;

        writer.WriteStartArray();

        foreach (var (type, name) in enums)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", ++id);
            writer.WriteString("name", name);
            writer.WriteString("type", "enum");
            writer.WriteString("storageType", "string");
            writer.WriteBoolean("valuesAsFlags", false);
            writer.WriteStartArray("values");
            foreach (var value in Enum.GetNames(type))
                writer.WriteStringValue(value);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        if (classes.Any(c => c.Members.Any(m => m.CustomType == "Vector2")))
        {
            WriteClass(writer, ++id, "Vector2", [new("x", "float", null, 0d), new("y", "float", null, 0d)], ["property"]);
        }

        foreach (var (name, members) in classes)
            WriteClass(writer, ++id, name, members, ["property", "object", "tile"]);

        writer.WriteEndArray();
    }

    private static void WriteClass(Utf8JsonWriter writer, int id, string name, List<Member> members, string[] useAs)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", id);
        writer.WriteString("name", name);
        writer.WriteString("type", "class");
        writer.WriteString("color", "#ffa0a0a4");
        writer.WriteBoolean("drawFill", true);
        writer.WriteStartArray("members");

        foreach (var member in members)
        {
            writer.WriteStartObject();
            writer.WriteString("name", member.Name);
            writer.WriteString("type", member.Type);
            if (member.CustomType is not null)
                writer.WriteString("propertyType", member.CustomType);

            writer.WritePropertyName("value");
            switch (member.Value)
            {
                case bool flag: writer.WriteBooleanValue(flag); break;
                case string text: writer.WriteStringValue(text); break;
                case decimal whole: writer.WriteNumberValue(whole); break;
                // Tiled cannot hold infinity.
                case double real: writer.WriteNumberValue(double.IsFinite(real) ? real : 0); break;
                case Vector2 vector:
                    writer.WriteStartObject();
                    writer.WriteNumber("x", float.IsFinite(vector.X) ? vector.X : 0);
                    writer.WriteNumber("y", float.IsFinite(vector.Y) ? vector.Y : 0);
                    writer.WriteEndObject();
                    break;
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("useAs");
        foreach (var use in useAs)
            writer.WriteStringValue(use);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
