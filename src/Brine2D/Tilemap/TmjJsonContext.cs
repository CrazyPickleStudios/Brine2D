using System.Text.Json.Serialization;

namespace Brine2D.Tilemap;

/// <summary>
/// Source-generated JSON metadata for Tiled files, so loading maps needs no runtime reflection.
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(TmjMap))]
[JsonSerializable(typeof(TmjTileset))]
internal sealed partial class TmjJsonContext : JsonSerializerContext;
