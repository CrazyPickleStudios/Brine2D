using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Brine2D.ECS.Serialization;

/// <summary>
/// Serializes and deserializes entities to/from JSON. The save and load code for each component
/// class is generated when you build, so no registration is needed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Behaviors are not serialized.</b> Only components are persisted. Re-add behaviors
/// after restore (e.g., by instantiating through a prefab) or add them manually.
/// </para>
/// <para>
/// <b>Entity ID remapping.</b> When a world is restored, every entity receives a new
/// runtime ID assigned by the global counter. The original IDs captured in the snapshot
/// are used only to reconstruct the parent–child hierarchy and are discarded afterwards.
/// Any component that stores a cross-entity reference as a <see langword="long"/> entity ID
/// will hold a stale value after restore. Re-resolve such references by entity name or tag
/// after calling <see cref="RestoreWorldFromSnapshot"/>.
/// </para>
/// <para>
/// <b>NativeAOT / trimming.</b> Generated components work in trimmed and AOT games. The build warns
/// about any component or property the generator cannot handle; those are saved with reflection,
/// which such games do not have.
/// </para>
/// </remarks>
public class EntitySerializer
{
    // Locates the open-generic AddComponent<T>(T component) overload — the one that takes
    // a single parameter of the generic type T (not Action<T> and not parameterless).
    // Internal so ComponentTypeRegistry can reuse it for RegisterAllComponents / RegisterByType.
    internal static MethodInfo AddComponentMethod => _addComponentMethod ??=
        typeof(Entity)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .First(m =>
                m.Name == nameof(Entity.AddComponent) &&
                m.IsGenericMethodDefinition &&
                m.GetGenericArguments().Length == 1 &&
                m.GetParameters() is { Length: 1 } p &&
                p[0].ParameterType == m.GetGenericArguments()[0]);

    private static MethodInfo? _addComponentMethod;

    private readonly ILogger<EntitySerializer>? _logger;
    private readonly List<JsonConverter> _userConverters = new();
    private readonly ComponentJson _json;
    private readonly JsonSerializerOptions _options;

    /// <summary>
    /// Creates the default <see cref="JsonSerializerOptions"/> used by both
    /// <see cref="EntitySerializer"/> and <see cref="ComponentTypeRegistry"/>.
    /// </summary>
    internal static JsonSerializerOptions CreateDefaultOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new Vector2Converter() },
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
            IncludeFields = false,
            // Joint break forces and wall angle limits default to infinity.
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
        };

        // Only the reflection fallback needs this, and it builds types at run time.
        if (RuntimeFeature.IsDynamicCodeSupported)
            options.Converters.Insert(0, new JsonStringEnumConverter());

        return options;
    }

    public EntitySerializer(ILogger<EntitySerializer>? logger = null)
    {
        _logger = logger;
        _options = CreateDefaultOptions();
        _json = new ComponentJson(_options, _userConverters);
    }

    /// <summary>
    /// Registers a custom JSON converter for a specific type.
    /// Use this to provide custom serialization for user-defined types.
    /// </summary>
    /// <example>
    /// <code>
    /// serializer.RegisterConverter(new MyCustomTypeConverter());
    /// </code>
    /// </example>
    public void RegisterConverter(JsonConverter converter)
    {
        _options.Converters.Add(converter);
        _userConverters.Add(converter);
        _logger?.LogDebug("Registered custom converter: {ConverterType}", converter.GetType().Name);
    }

    /// <summary>
    /// Registers multiple custom JSON converters.
    /// </summary>
    public void RegisterConverters(params JsonConverter[] converters)
    {
        foreach (var converter in converters)
        {
            RegisterConverter(converter);
        }
    }

    /// <summary>
    /// Gets the current JSON serializer options (for advanced customization).
    /// </summary>
    public JsonSerializerOptions Options => _options;

    /// <summary>
    /// Creates a snapshot of an entity.
    /// </summary>
    /// <remarks>
    /// Only components are persisted. Behaviors are not serialized; they must be
    /// re-applied after restore (e.g., by instantiating through a prefab and then
    /// restoring component state, or by re-adding behaviors manually).
    /// <para>
    /// <b>ID remapping:</b> <see cref="EntitySnapshot.Id"/> captures the entity's runtime ID
    /// so that <see cref="RestoreWorldFromSnapshot"/> can rebuild parent–child hierarchy.
    /// Restored entities receive brand-new runtime IDs; the snapshot ID is not re-injected.
    /// Any component that stores a cross-entity reference as a <see cref="long"/> ID will
    /// hold a stale value after restore. Re-resolve such references by name or tag instead.
    /// </para>
    /// </remarks>
    public EntitySnapshot CreateSnapshot(Entity entity)
    {
        var snapshot = new EntitySnapshot
        {
            Id = entity.Id,
            Name = entity.Name,
            IsActive = entity.IsActive,
            Spawn = entity.SpawnName,
            ParentId = entity.Parent?.Id ?? 0L
        };

        snapshot.Tags.AddRange(entity.Tags);

        var behaviors = entity.GetAllBehaviors();
        if (behaviors.Count > 0 && entity.SpawnName is null)
            _logger?.LogWarning(
                "Entity '{EntityName}' has {Count} behavior(s) ({Types}) that will not be restored. " +
                "Create it with World.Spawn so loading can add them again.",
                entity.Name,
                behaviors.Count,
                string.Join(", ", behaviors.Select(b => b.GetType().Name)));

        foreach (var component in entity.GetAllComponents())
        {
            var componentType = component.GetType();

            try
            {
                if (ComponentSerializers.TryGet(componentType, out var generated))
                    snapshot.Components[generated!.Name] = generated.Serialize(component, _json);
                else if (JsonSerializer.IsReflectionEnabledByDefault)
                    snapshot.Components[componentType.FullName ?? componentType.Name] = SerializeWithReflection(component);
                else
                    _logger?.LogWarning("Component {Type} on entity {Entity} has no generated serializer and was not saved.",
                        componentType.Name, entity.Name);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to serialize component {Type} on entity {Entity}",
                    componentType.Name, entity.Name);
            }
        }

        return snapshot;
    }

    /// <summary>
    /// Creates a snapshot of the entire world.
    /// </summary>
    public WorldSnapshot CreateWorldSnapshot(IEntityWorld world)
    {
        var snapshot = new WorldSnapshot();

        foreach (var entity in world.Entities)
        {
            snapshot.Entities.Add(CreateSnapshot(entity));
        }

        _logger?.LogInformation("Created world snapshot with {Count} entities", snapshot.Entities.Count);
        return snapshot;
    }

    /// <summary>
    /// Saves a world snapshot to a file.
    /// </summary>
    public async Task SaveWorldAsync(IEntityWorld world, string path, CancellationToken cancellationToken = default)
    {
        var snapshot = CreateWorldSnapshot(world);
        var json = JsonSerializer.Serialize(snapshot, Brine2DSnapshotContext.Default.WorldSnapshot);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(path, json, cancellationToken);
        _logger?.LogInformation("World saved to: {Path}", path);
    }

    /// <summary>
    /// Loads a world snapshot from a file.
    /// </summary>
    public async Task<WorldSnapshot> LoadWorldAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Save file not found: {path}");

        var json = await File.ReadAllTextAsync(path, cancellationToken);
        var snapshot = JsonSerializer.Deserialize(json, Brine2DSnapshotContext.Default.WorldSnapshot);

        if (snapshot == null)
            throw new InvalidOperationException("Failed to deserialize world snapshot");

        _logger?.LogInformation("World loaded from: {Path} ({Count} entities)", path, snapshot.Entities.Count);
        return snapshot;
    }

    /// <summary>
    /// Restores entities from a snapshot into the world, preserving the parent–child hierarchy.
    /// CLEARS the existing world's entities first, but leaves registered systems intact.
    /// </summary>
    /// <remarks>
    /// Uses a two-pass strategy: all entities are created in the first pass, then parent–child
    /// relationships are re-established in the second pass using the snapshot IDs recorded by
    /// <see cref="CreateSnapshot"/>. This means <see cref="EntitySnapshot.Id"/> values are
    /// used as keys during restore but are not injected back into the restored entities' runtime IDs.
    /// </remarks>
    public void RestoreWorldFromSnapshot(IEntityWorld world, WorldSnapshot snapshot)
    {
        world.ClearEntities();
        world.Flush();

        // Pass 1 — create all entities and map snapshot ID -> restored entity.
        // Parents come first: spawning one may create children that later snapshots describe.
        var idMap = new Dictionary<long, Entity>(snapshot.Entities.Count);
        var spawnedChildren = new Dictionary<Entity, List<Entity>>();
        var byId = new Dictionary<long, EntitySnapshot>();
        foreach (var e in snapshot.Entities.Where(e => e.Id != 0))
            byId[e.Id] = e;
        var restored = new HashSet<EntitySnapshot>(ReferenceEqualityComparer.Instance);

        void Restore(EntitySnapshot current)
        {
            if (!restored.Add(current)) return;

            Entity? parent = null;
            if (byId.TryGetValue(current.ParentId, out var parentSnapshot))
            {
                Restore(parentSnapshot);
                idMap.TryGetValue(parentSnapshot.Id, out parent);
            }

            // Take the matching child the parent's spawnable made, rather than creating a second one.
            Entity? entity = null;
            if (parent is not null && spawnedChildren.TryGetValue(parent, out var candidates))
            {
                entity = candidates.Find(c => c.SpawnName == current.Spawn && c.Name == current.Name)
                         ?? candidates.Find(c => c.SpawnName == current.Spawn && current.Spawn is not null);
                if (entity is not null) candidates.Remove(entity);
            }

            if (entity is not null)
            {
                ApplySnapshot(entity, current);
            }
            else
            {
                entity = RestoreEntity(world, current);
                Track(entity);
            }

            if (current.Id != 0)
                idMap[current.Id] = entity;
        }

        void Track(Entity entity)
        {
            if (entity.SpawnName is null && entity.Children.Count == 0) return;

            spawnedChildren[entity] = [.. entity.Children];
            foreach (var child in entity.Children)
                Track(child);
        }

        // Saved references hold old ids. Keep them empty until every entity exists.
        var restoredById = new Dictionary<long, Entity>();
        EntityReferenceConverter.Restored = restoredById;
        try
        {
            foreach (var entitySnapshot in snapshot.Entities)
                Restore(entitySnapshot);

            foreach (var (id, entity) in idMap)
                restoredById[id] = entity;

            foreach (var entitySnapshot in snapshot.Entities)
            {
                if (idMap.TryGetValue(entitySnapshot.Id, out var entity))
                    ApplyReferences(entity, entitySnapshot);
            }
        }
        finally
        {
            EntityReferenceConverter.Restored = null;
        }

        // Children a spawnable made that the save does not have were removed during play.
        foreach (var child in spawnedChildren.Values.SelectMany(c => c))
            child.Destroy();

        world.Flush();

        // Pass 2 — re-parent using the snapshot ID map
        foreach (var entitySnapshot in snapshot.Entities)
        {
            if (entitySnapshot.ParentId == 0) continue;
            if (!idMap.TryGetValue(entitySnapshot.Id, out var child)) continue;
            if (!idMap.TryGetValue(entitySnapshot.ParentId, out var parent)) continue;
            child.SetParent(parent);
        }

        _logger?.LogInformation("Restored {Count} entities from snapshot", snapshot.Entities.Count);
        if (snapshot.Entities.Count > 0)
            _logger?.LogDebug(
                "Behaviors are not persisted in snapshots and have not been restored. " +
                "Re-add behaviors after restore (e.g., via prefab instantiation) or apply them manually.");
    }

    /// <summary>
    /// Restores a single entity from a snapshot.
    /// </summary>
    public Entity RestoreEntity(IEntityWorld world, EntitySnapshot snapshot)
    {
        if (snapshot.Spawn is not null && SpawnableRegistry.Contains(snapshot.Spawn))
        {
            var spawned = world.Spawn(snapshot.Spawn);
            ApplySnapshot(spawned, snapshot);
            return spawned;
        }

        if (snapshot.Spawn is not null)
            _logger?.LogWarning(
                "Entity '{EntityName}' was spawned as '{Spawn}', which is not registered. It is restored from its saved values only.",
                snapshot.Name, snapshot.Spawn);

        var entity = world.CreateEntity(snapshot.Name);
        entity.SpawnName = snapshot.Spawn;
        entity.IsActive = snapshot.IsActive;

        foreach (var tag in snapshot.Tags)
            entity.AddTag(tag);

        foreach (var (typeName, data) in snapshot.Components)
            TryRestoreComponent(entity, typeName, data);

        return entity;
    }

    // Makes an entity a spawnable has already set up match the save.
    private void ApplySnapshot(Entity entity, EntitySnapshot snapshot)
    {
        entity.Name = snapshot.Name;

        foreach (var tag in entity.Tags.Except(snapshot.Tags).ToList())
            entity.RemoveTag(tag);
        foreach (var tag in snapshot.Tags)
            entity.AddTag(tag);

        var existing = entity.GetAllComponents().ToDictionary(c => c.GetType().FullName ?? c.GetType().Name);

        // A component the save lacks was removed during play. Ones that cannot be saved are left alone.
        foreach (var (typeName, component) in existing)
        {
            if (!snapshot.Components.ContainsKey(typeName) && ComponentSerializers.TryGet(component.GetType(), out var generated))
                generated!.Remove(entity);
        }

        foreach (var (typeName, data) in snapshot.Components)
        {
            if (existing.TryGetValue(typeName, out var component) && ComponentSerializers.TryGet(component.GetType(), out var generated))
            {
                try
                {
                    generated!.Apply(component, data, _json);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Failed to restore component {Type} on entity {Entity}", typeName, snapshot.Name);
                }
            }
            else
            {
                TryRestoreComponent(entity, typeName, data);
            }
        }

        entity.IsActive = snapshot.IsActive;
    }

    // Reads again the components that refer to other entities, now that all of them exist.
    private void ApplyReferences(Entity entity, EntitySnapshot snapshot)
    {
        foreach (var component in entity.GetAllComponents())
        {
            var type = component.GetType();

            if (snapshot.Components.TryGetValue(type.FullName ?? type.Name, out var data)
                && data.GetRawText().Contains($"\"{EntityReferenceConverter.Key}\"", StringComparison.Ordinal)
                && ComponentSerializers.TryGet(type, out var generated))
            {
                try
                {
                    generated!.Apply(component, data, _json);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Failed to restore references in {Type} on entity {Entity}", type.Name, entity.Name);
                }
            }
        }
    }

    private void TryRestoreComponent(Entity entity, string typeName, JsonElement data)
    {
        try
        {
            RestoreComponent(entity, typeName, data);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to restore component {Type} on entity {Entity}", typeName, entity.Name);
        }
    }

    /// <summary>
    /// Restores a component from JSON data onto an entity.
    /// The component is fully deserialized before being attached so that
    /// <see cref="Component.OnAdded"/> fires with all restored values in place.
    /// </summary>
    private void RestoreComponent(Entity entity, string componentTypeName, JsonElement componentData)
    {
        if (ComponentSerializers.TryGet(componentTypeName, out var generated))
            generated!.Restore(entity, componentData, _json);
        else if (JsonSerializer.IsReflectionEnabledByDefault)
            RestoreWithReflection(entity, componentTypeName, componentData);
        else
            _logger?.LogWarning("Component type '{TypeName}' has no generated serializer and was skipped.", componentTypeName);
    }

    // The two methods below cover components the generator could not handle, where .NET still allows it.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    private JsonElement SerializeWithReflection(Component component)
    {
        _options.TypeInfoResolver ??= new DefaultJsonTypeInfoResolver();
        return JsonSerializer.SerializeToElement(component, component.GetType(), _options);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    private void RestoreWithReflection(Entity entity, string componentTypeName, JsonElement componentData)
    {
        _options.TypeInfoResolver ??= new DefaultJsonTypeInfoResolver();
        var componentType = FindComponentType(componentTypeName);
        if (componentType == null)
        {
            _logger?.LogWarning("Component type not found: {TypeName}", componentTypeName);
            return;
        }

        var component = JsonSerializer.Deserialize(componentData.GetRawText(), componentType, _options) as Component;

        if (component == null)
        {
            _logger?.LogWarning("Failed to deserialize component: {TypeName}", componentTypeName);
            return;
        }

        var genericMethod = AddComponentMethod.MakeGenericMethod(componentType);
        genericMethod.Invoke(entity, [component]);
    }

    /// <summary>
    /// Finds a component type by its full name or simple name.
    /// Searches all loaded assemblies.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    [UnconditionalSuppressMessage("Trimming", "IL2057", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    [UnconditionalSuppressMessage("Trimming", "IL2096", Justification = "Only called when JsonSerializer.IsReflectionEnabledByDefault.")]
    private Type? FindComponentType(string typeName)
    {
        // Try exact match first
        var type = Type.GetType(typeName);
        if (type != null)
            return type;

        // Search all loaded assemblies
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            type = assembly.GetType(typeName);
            if (type != null)
                return type;

            // Try simple name match (without namespace). GetTypes() can throw on
            // assemblies with unresolvable type references (e.g. native-interop glue),
            // so use GetLoadedModules / catch the specific exception and keep searching.
            Type[]? allTypes = null;
            try { allTypes = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { allTypes = ex.Types!; }

            if (allTypes != null)
            {
                var simpleNameMatch = Array.Find(allTypes,
                    t => t != null && (t.Name == typeName || t.FullName == typeName));
                if (simpleNameMatch != null)
                    return simpleNameMatch;
            }
        }

        return null;
    }

    /// <summary>
    /// Loads and restores a world from a file.
    /// CLEARS the existing world first!
    /// </summary>
    public async Task LoadAndRestoreWorldAsync(IEntityWorld world, string path, CancellationToken cancellationToken = default)
    {
        var snapshot = await LoadWorldAsync(path, cancellationToken);
        RestoreWorldFromSnapshot(world, snapshot);
        _logger?.LogInformation("World loaded and restored from: {Path}", path);
    }
}

/// <summary>
/// JSON converter for Vector2.
/// </summary>
public class Vector2Converter : JsonConverter<Vector2>
{
    public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException();

        float x = 0, y = 0;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                return new Vector2(x, y);

            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                var propertyName = reader.GetString();
                reader.Read();

                switch (propertyName?.ToLower())
                {
                    case "x":
                        x = reader.GetSingle();
                        break;
                    case "y":
                        y = reader.GetSingle();
                        break;
                }
            }
        }

        throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteEndObject();
    }
}