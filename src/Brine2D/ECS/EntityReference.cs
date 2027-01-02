using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brine2D.ECS;

/// <summary>
/// A link from a component to another entity that survives saving and loading a world.
/// </summary>
/// <remarks>
/// Entities get new ids when a world is loaded. <see cref="Serialization.EntitySerializer.RestoreWorldFromSnapshot"/>
/// updates references to match, and empties ones whose target was not saved. Restoring a single
/// entity leaves the id as it was.
/// </remarks>
/// <example>
/// <code>
/// public EntityReference Door { get; set; }
///
/// switchComponent.Door = door;
/// switchComponent.Door.Find(World)?.Destroy();
/// </code>
/// </example>
/// <param name="Id">The target's <see cref="Entity.Id"/>, or 0 for none.</param>
[JsonConverter(typeof(EntityReferenceConverter))]
public readonly record struct EntityReference(long Id)
{
    /// <summary>Refers to an entity, or to nothing.</summary>
    public static implicit operator EntityReference(Entity? entity) => new(entity?.Id ?? 0);

    /// <summary>The target entity, or null if there is none or it no longer exists.</summary>
    public Entity? Find(IEntityWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Id == 0 ? null : world.GetEntityById(Id);
    }
}

/// <summary>Saves an <see cref="EntityReference"/> as <c>{"$entity": id}</c>.</summary>
public sealed class EntityReferenceConverter : JsonConverter<EntityReference>
{
    internal const string Key = "$entity";

    // Saved ids to restored ids, while a world is being loaded.
    [ThreadStatic]
    internal static IReadOnlyDictionary<long, Entity>? Restored;

    /// <inheritdoc/>
    public override EntityReference Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var id = document.RootElement.GetProperty(Key).GetInt64();

        return Restored is null ? new EntityReference(id) : Restored.GetValueOrDefault(id);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, EntityReference value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(Key, value.Id);
        writer.WriteEndObject();
    }
}
