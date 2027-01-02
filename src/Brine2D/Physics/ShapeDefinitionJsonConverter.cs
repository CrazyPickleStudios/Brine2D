using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brine2D.Physics;

/// <summary>
/// Reads and writes any <see cref="ShapeDefinition"/>, using a <c>type</c> property to record which
/// shape it is. Written by hand so it needs no reflection in trimmed and ahead-of-time compiled games.
/// </summary>
public sealed class ShapeDefinitionJsonConverter : JsonConverter<ShapeDefinition>
{
    /// <inheritdoc/>
    /// <remarks>
    /// Returns null for a shape with no <c>type</c>. Older snapshots wrote every shape as an empty
    /// object, and the rest of the body should still load.
    /// </remarks>
    public override ShapeDefinition? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var json = document.RootElement;

        if (!json.TryGetProperty("type", out var type))
            return null;

        return type.GetString() switch
        {
            "circle" => new CircleShape(Float(json, "radius")) { Offset = Vector(json, "offset") },
            "box" => new BoxShape(Float(json, "width"), Float(json, "height"))
            {
                Offset = Vector(json, "offset"),
                Angle = Float(json, "angle")
            },
            "capsule" => new CapsuleShape(Vector(json, "center1"), Vector(json, "center2"), Float(json, "radius"))
            {
                Offset = Vector(json, "offset")
            },
            "polygon" => new PolygonShape(Vectors(json, "vertices"), Float(json, "radius"))
            {
                Offset = Vector(json, "offset")
            },
            "chain" => new ChainShape(Vectors(json, "points"), json.GetProperty("isLoop").GetBoolean())
            {
                SegmentMaterials = Materials(json)
            },
            "segment" => new SegmentShape(Vector(json, "point1"), Vector(json, "point2"))
            {
                Offset = Vector(json, "offset")
            },
            var unknown => throw new JsonException($"Unknown shape type '{unknown}'.")
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, ShapeDefinition value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        switch (value)
        {
            case CircleShape circle:
                writer.WriteString("type", "circle");
                writer.WriteNumber("radius", circle.Radius);
                Write(writer, "offset", circle.Offset);
                break;
            case BoxShape box:
                writer.WriteString("type", "box");
                writer.WriteNumber("width", box.Width);
                writer.WriteNumber("height", box.Height);
                writer.WriteNumber("angle", box.Angle);
                Write(writer, "offset", box.Offset);
                break;
            case CapsuleShape capsule:
                writer.WriteString("type", "capsule");
                Write(writer, "center1", capsule.Center1);
                Write(writer, "center2", capsule.Center2);
                writer.WriteNumber("radius", capsule.Radius);
                Write(writer, "offset", capsule.Offset);
                break;
            case PolygonShape polygon:
                writer.WriteString("type", "polygon");
                Write(writer, "vertices", polygon.VerticesSpan);
                writer.WriteNumber("radius", polygon.Radius);
                Write(writer, "offset", polygon.Offset);
                break;
            case ChainShape chain:
                writer.WriteString("type", "chain");
                Write(writer, "points", chain.Points);
                writer.WriteBoolean("isLoop", chain.IsLoop);
                if (chain.SegmentMaterials is { } materials)
                {
                    writer.WriteStartArray("segmentMaterials");
                    foreach (var (friction, restitution) in materials)
                    {
                        writer.WriteStartObject();
                        writer.WriteNumber("friction", friction);
                        writer.WriteNumber("restitution", restitution);
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                break;
            case SegmentShape segment:
                writer.WriteString("type", "segment");
                Write(writer, "point1", segment.Point1);
                Write(writer, "point2", segment.Point2);
                Write(writer, "offset", segment.Offset);
                break;
            default:
                throw new JsonException($"Unknown shape type '{value.GetType().Name}'.");
        }

        writer.WriteEndObject();
    }

    private static float Float(JsonElement json, string name) => json.GetProperty(name).GetSingle();

    private static Vector2 Vector(JsonElement json, string name) => ToVector(json.GetProperty(name));

    private static Vector2 ToVector(JsonElement json) => new(Float(json, "x"), Float(json, "y"));

    private static Vector2[] Vectors(JsonElement json, string name)
        => json.GetProperty(name).EnumerateArray().Select(ToVector).ToArray();

    private static (float Friction, float Restitution)[]? Materials(JsonElement json)
        => json.TryGetProperty("segmentMaterials", out var materials)
            ? materials.EnumerateArray().Select(m => (Float(m, "friction"), Float(m, "restitution"))).ToArray()
            : null;

    private static void Write(Utf8JsonWriter writer, string name, Vector2 value)
    {
        writer.WritePropertyName(name);
        WriteVector(writer, value);
    }

    private static void Write(Utf8JsonWriter writer, string name, ReadOnlySpan<Vector2> values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
            WriteVector(writer, value);
        writer.WriteEndArray();
    }

    private static void WriteVector(Utf8JsonWriter writer, Vector2 value)
    {
        writer.WriteStartObject();
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteEndObject();
    }
}
