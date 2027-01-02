using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Brine2D.Core;

namespace Brine2D.ECS.Serialization;

/// <summary>
/// Fills component properties from text values named "Component.Property", such as Tiled custom
/// properties.
/// </summary>
internal static class ComponentProperties
{
    private static readonly ComponentJson Json = new(EntitySerializer.CreateDefaultOptions(), []);

    /// <summary>
    /// Sets each named property on the entity's components. Names without a dot are ignored.
    /// Anything that cannot be set is skipped with a trace warning.
    /// </summary>
    public static void Apply(Entity entity, IReadOnlyDictionary<string, string> values)
    {
        foreach (var (key, text) in values)
        {
            var dot = key.LastIndexOf('.');
            if (dot <= 0 || dot == key.Length - 1) continue;

            var problem = Set(entity, key[..dot], key[(dot + 1)..], text);
            if (problem is not null)
                Trace.TraceWarning($"[Brine2D] '{key}' was not set on '{entity.Name}': {problem}");
        }
    }

    // Returns what went wrong, or null.
    private static string? Set(Entity entity, string componentName, string propertyName, string text)
    {
        var component = entity.GetAllComponents().FirstOrDefault(c =>
            string.Equals(c.GetType().Name, componentName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.GetType().FullName, componentName, StringComparison.OrdinalIgnoreCase));

        if (component is null) return $"it has no component named '{componentName}'.";

        if (!ComponentSerializers.TryGet(component.GetType(), out var entry))
            return $"'{componentName}' has no generated serializer.";

        var property = entry!.Properties.FirstOrDefault(p => string.Equals(p, propertyName, StringComparison.OrdinalIgnoreCase));
        if (property is null) return $"'{componentName}' has no saved property named '{propertyName}'.";

        // The current value hints at the type. A null one is left out, so every reading is tried.
        JsonElement? current = entry.Serialize(component, Json).TryGetProperty(property, out var found) ? found : null;

        foreach (var value in Readings(text, current))
        {
            var data = new JsonObject { [property] = value };

            try
            {
                using var document = JsonDocument.Parse(data.ToJsonString());
                entry.Apply(component, document.RootElement, Json);
                return null;
            }
            catch (Exception ex) when (ex is InvalidOperationException or JsonException or FormatException
                                           or ArgumentException or KeyNotFoundException or OverflowException)
            {
                // Wrong reading for this type; try the next.
            }
        }

        return $"'{text}' is not a valid value for it.";
    }

    // The ways the text could be meant, most likely first.
    private static IEnumerable<JsonNode> Readings(string text, JsonElement? current)
    {
        if (current is { ValueKind: JsonValueKind.String })
            yield return JsonValue.Create(text)!;

        if (TryColor(text, out var color))
        {
            yield return new JsonObject { ["r"] = color.R, ["g"] = color.G, ["b"] = color.B, ["a"] = color.A };
        }

        if (bool.TryParse(text, out var flag))
        {
            yield return JsonValue.Create(flag);
        }
        else if (TryParseJson(text) is { } parsed)
        {
            // A Tiled class property lists only the members that were changed, so keep the others.
            if (parsed is JsonObject changes && current is { ValueKind: JsonValueKind.Object })
                yield return Merge(JsonObject.Create(current.Value)!, changes);
            else
                yield return parsed;
        }

        yield return JsonValue.Create(text)!;
    }

    private static JsonNode? TryParseJson(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonObject Merge(JsonObject target, JsonObject changes)
    {
        foreach (var (name, value) in changes)
        {
            var existing = target.Select(p => p.Key)
                .FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) ?? name;

            if (value is JsonObject nested && target[existing] is JsonObject inner)
                Merge(inner, nested);
            else
                target[existing] = value?.DeepClone();
        }

        return target;
    }

    // Tiled writes colors as #RRGGBB or #AARRGGBB.
    private static bool TryColor(string text, out Color color)
    {
        color = default;
        if (text.Length is not (7 or 9) || text[0] != '#' || !text.Skip(1).All(char.IsAsciiHexDigit))
            return false;

        color = Tilemap.TmjLoader.ParseTiledColor(text);
        return true;
    }
}
