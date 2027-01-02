using System.Text.Json;
using System.Text.Json.Nodes;

namespace Brine2D.Tilemap;

/// <summary>
/// Fills in objects placed from Tiled templates. The map only holds a link to the template and what
/// was changed on that copy.
/// </summary>
internal static class TmjTemplates
{
    private const long FlipBits = 0xE0000000L;

    public static async Task<string> ExpandAsync(string json, string mapPath, CancellationToken cancellationToken)
    {
        if (!json.Contains("\"template\"", StringComparison.Ordinal)) return json;
        if (JsonNode.Parse(json) is not JsonObject map) return json;

        var mapDirectory = Path.GetDirectoryName(mapPath) ?? string.Empty;
        var templates = new Dictionary<string, JsonObject>(StringComparer.Ordinal);

        await ExpandLayersAsync(map["layers"] as JsonArray, map, mapDirectory, templates, cancellationToken);
        return map.ToJsonString();
    }

    private static async Task ExpandLayersAsync(
        JsonArray? layers, JsonObject map, string mapDirectory,
        Dictionary<string, JsonObject> templates, CancellationToken cancellationToken)
    {
        foreach (var layer in layers?.OfType<JsonObject>() ?? [])
        {
            await ExpandLayersAsync(layer["layers"] as JsonArray, map, mapDirectory, templates, cancellationToken);

            if (layer["objects"] is not JsonArray objects) continue;

            for (var i = 0; i < objects.Count; i++)
            {
                if (objects[i] is not JsonObject placed || (string?)placed["template"] is not { Length: > 0 } source)
                    continue;

                var path = Path.GetFullPath(Path.Combine(mapDirectory, source));
                if (!templates.TryGetValue(path, out var template))
                    templates[path] = template = await LoadAsync(path, cancellationToken);

                objects[i] = Combine(template, placed, path, map, mapDirectory);
            }
        }
    }

    private static async Task<JsonObject> LoadAsync(string path, CancellationToken cancellationToken)
    {
        if (!path.EndsWith(".tj", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException(
                $"Object template \"{path}\" is not in JSON format. In Tiled, save templates as .tj.");

        if (!File.Exists(path))
            throw new FileNotFoundException($"Object template not found: {path}", path);

        return JsonNode.Parse(await File.ReadAllTextAsync(path, cancellationToken)) as JsonObject
            ?? throw new InvalidOperationException($"Failed to parse object template: {path}");
    }

    // The template's object with the placed copy's changes on top.
    private static JsonObject Combine(
        JsonObject template, JsonObject placed, string templatePath, JsonObject map, string mapDirectory)
    {
        var result = (template["object"] as JsonObject)?.DeepClone().AsObject() ?? new JsonObject();

        // A template's tile is numbered within its own tileset; renumber it for this map.
        if (result["gid"] is { } gid && template["tileset"] is JsonObject tileset && !placed.ContainsKey("gid"))
            result["gid"] = MapGid((long)gid, tileset, templatePath, map, mapDirectory);

        foreach (var (key, value) in placed)
        {
            if (key == "template") continue;

            if (key == "properties" && result[key] is JsonArray inherited && value is JsonArray changed)
                MergeProperties(inherited, changed);
            else
                result[key] = value?.DeepClone();
        }

        return result;
    }

    private static long MapGid(long gid, JsonObject tileset, string templatePath, JsonObject map, string mapDirectory)
    {
        var source = Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(templatePath) ?? string.Empty, (string?)tileset["source"] ?? string.Empty));

        foreach (var candidate in (map["tilesets"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            if ((string?)candidate["source"] is { } other
                && string.Equals(Path.GetFullPath(Path.Combine(mapDirectory, other)), source, StringComparison.OrdinalIgnoreCase))
            {
                var local = (gid & ~FlipBits) - (long)tileset["firstgid"]!;
                return ((long)candidate["firstgid"]! + local) | (gid & FlipBits);
            }
        }

        throw new InvalidOperationException(
            $"Object template \"{templatePath}\" uses the tileset \"{source}\", which the map does not include.");
    }

    private static void MergeProperties(JsonArray inherited, JsonArray changed)
    {
        foreach (var property in changed.OfType<JsonObject>())
        {
            var name = (string?)property["name"];
            var existing = inherited.OfType<JsonObject>().FirstOrDefault(p => (string?)p["name"] == name);

            if (existing is null)
                inherited.Add(property.DeepClone());
            else if (existing["value"] is JsonObject members && property["value"] is JsonObject overrides)
            {
                foreach (var (key, value) in overrides)
                    members[key] = value?.DeepClone();
            }
            else
                existing["value"] = property["value"]?.DeepClone();
        }
    }
}
