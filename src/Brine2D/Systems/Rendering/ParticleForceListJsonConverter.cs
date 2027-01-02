using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brine2D.Systems.Rendering;

/// <summary>
/// Reads and writes a list of particle forces, using a <c>type</c> property to record which force
/// each one is. Forces of your own must be added with <see cref="ParticleForceRegistry"/>; others are
/// skipped with a trace warning so that the rest of the emitter is still saved.
/// </summary>
public sealed class ParticleForceListJsonConverter : JsonConverter<List<IParticleForce>>
{
    internal const string PointAttractorName = "pointAttractor";
    internal const string DirectionalWindName = "directionalWind";

    /// <inheritdoc/>
    public override List<IParticleForce> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var forces = new List<IParticleForce>();

        foreach (var json in document.RootElement.EnumerateArray())
        {
            var type = json.TryGetProperty("type", out var property) ? property.GetString() : null;
            var force = type switch
            {
                PointAttractorName => new PointAttractor
                {
                    Position = Vector(json, "position"),
                    Strength = json.GetProperty("strength").GetSingle(),
                    MinDistance = json.GetProperty("minDistance").GetSingle(),
                    UseInverseSquare = json.GetProperty("useInverseSquare").GetBoolean()
                },
                DirectionalWindName => new DirectionalWind { Acceleration = Vector(json, "acceleration") },
                null => null,
                _ => ParticleForceRegistry.Deserialize(type, json.GetProperty("data"))
            };

            if (force is null)
                Trace.TraceWarning($"[Brine2D] Skipped a particle force of unknown type '{type}'. Register it with ParticleForceRegistry before loading.");
            else
                forces.Add(force);
        }

        return forces;
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, List<IParticleForce> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();

        foreach (var force in value)
        {
            switch (force)
            {
                case PointAttractor attractor:
                    writer.WriteStartObject();
                    writer.WriteString("type", PointAttractorName);
                    Write(writer, "position", attractor.Position);
                    writer.WriteNumber("strength", attractor.Strength);
                    writer.WriteNumber("minDistance", attractor.MinDistance);
                    writer.WriteBoolean("useInverseSquare", attractor.UseInverseSquare);
                    writer.WriteEndObject();
                    break;
                case DirectionalWind wind:
                    writer.WriteStartObject();
                    writer.WriteString("type", DirectionalWindName);
                    Write(writer, "acceleration", wind.Acceleration);
                    writer.WriteEndObject();
                    break;
                case not null when ParticleForceRegistry.TrySerialize(force, out var name, out var data):
                    writer.WriteStartObject();
                    writer.WriteString("type", name);
                    writer.WritePropertyName("data");
                    data.WriteTo(writer);
                    writer.WriteEndObject();
                    break;
                default:
                    Trace.TraceWarning($"[Brine2D] Particle force '{force?.GetType().Name}' was not saved. Register it with ParticleForceRegistry.");
                    break;
            }
        }

        writer.WriteEndArray();
    }

    private static Vector2 Vector(JsonElement json, string name)
    {
        var vector = json.GetProperty(name);
        return new Vector2(vector.GetProperty("x").GetSingle(), vector.GetProperty("y").GetSingle());
    }

    private static void Write(Utf8JsonWriter writer, string name, Vector2 value)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteEndObject();
    }
}
