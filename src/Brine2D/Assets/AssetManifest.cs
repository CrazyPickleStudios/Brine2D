using Brine2D.Audio;
using Brine2D.Rendering;
using Brine2D.Rendering.TextureAtlas;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Brine2D.Assets;

/// <summary>
/// Base class for typed asset manifests.
/// Subclass it, declare your assets as <see cref="AssetRef{T}"/> fields, then pass
/// the manifest to <see cref="IAssetLoader.PreloadAsync"/> in your scene's OnLoadAsync.
/// </summary>
/// <example>
/// <code>
/// public class LevelAssets : AssetManifest
/// {
///     public readonly AssetRef&lt;ITexture&gt;    Tileset   = Texture("assets/images/tileset.png", TextureScaleMode.Nearest);
///     public readonly AssetRef&lt;ITexture&gt;    Player    = Texture("assets/images/player.png");
///     public readonly AssetRef&lt;ISoundEffect&gt; Jump      = Sound("assets/audio/jump.wav");
///     public readonly AssetRef&lt;IMusic&gt;       BgMusic   = Music("assets/audio/level1.ogg");
///     public readonly AssetRef&lt;IFont&gt;        HUDFont   = Font("assets/fonts/hud.ttf", size: 20);
///     public readonly AssetRef&lt;ITextureAtlasCollection&gt; Sprites = Atlas("sprites", b =&gt; b.AddFolder("assets/sprites"));
/// }
/// </code>
/// </example>
// Keeps the fields and properties of every subclass when trimming: they are how assets are discovered.
[DynamicallyAccessedMembers(ManifestMembers)]
public abstract class AssetManifest
{
    private const DynamicallyAccessedMemberTypes ManifestMembers =
        DynamicallyAccessedMemberTypes.PublicFields |
        DynamicallyAccessedMemberTypes.NonPublicFields |
        DynamicallyAccessedMemberTypes.PublicProperties |
        DynamicallyAccessedMemberTypes.NonPublicProperties;

    private static readonly Lock _fieldCacheLock = new();
    private static readonly Dictionary<Type, FieldInfo[]> _fieldCache = new();
    private IReadOnlyList<IAssetRef>? _cachedRefs;
    private RefCountKey[]? _cachedUniqueKeys;

    /// <summary>Declares a texture asset.</summary>
    protected static AssetRef<ITexture> Texture(
        string path,
        TextureScaleMode scale = TextureScaleMode.Linear)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetCache.NormalizePath(path);
        return new(path, RefCountKey.ForTexture(AssetCache.ToKey(path), scale),
            (cache, ct) => cache.GetOrLoadTextureAsync(path, scale, ct));
    }

    /// <summary>Declares a sound effect asset (short, in-memory).</summary>
    protected static AssetRef<ISoundEffect> Sound(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetCache.NormalizePath(path);
        return new(path, RefCountKey.ForSound(AssetCache.ToKey(path)),
            (cache, ct) => cache.GetOrLoadSoundAsync(path, ct));
    }

    /// <summary>Declares a music asset (streamed).</summary>
    protected static AssetRef<IMusic> Music(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetCache.NormalizePath(path);
        return new(path, RefCountKey.ForMusic(AssetCache.ToKey(path)),
            (cache, ct) => cache.GetOrLoadMusicAsync(path, ct));
    }

    /// <summary>
    /// Declares a font asset.
    /// Size is part of the identity: Font("ui.ttf", 16) and Font("ui.ttf", 32)
    /// are two independent cached entries.
    /// </summary>
    protected static AssetRef<IFont> Font(string path, int size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = AssetCache.NormalizePath(path);
        return new(path, RefCountKey.ForFont(AssetCache.ToKey(path), size),
            (cache, ct) => cache.GetOrLoadFontAsync(path, size, ct));
    }

    /// <summary>
    /// Declares a texture atlas built from the textures that <paramref name="configure"/> adds.
    /// The atlas name is its identity: manifests that declare the same name share one atlas, and the
    /// configuration of the first declaration to load wins. Requires <c>AddTextureAtlasing()</c>.
    /// </summary>
    protected static AssetRef<ITextureAtlasCollection> Atlas(
        string name,
        Action<ITextureAtlasBuilder> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
        return new(name, RefCountKey.ForAtlas(AssetCache.ToKey(name)),
            (cache, ct) => cache.GetOrLoadAtlasAsync(name, configure, ct));
    }

    /// <summary>
    /// Returns all <see cref="AssetRef{T}"/> fields declared on this manifest instance.
    /// FieldInfo is cached per concrete type; resolved refs are cached per instance.
    /// </summary>
    internal IReadOnlyList<IAssetRef> GetAll()
    {
        var cached = Volatile.Read(ref _cachedRefs);
        if (cached is not null) return cached;

        var fields = GetCachedFields(GetType());

        var refs = new IAssetRef[fields.Length];
        for (var i = 0; i < fields.Length; i++)
        {
            if (fields[i].GetValue(this) is IAssetRef assetRef)
                refs[i] = assetRef;
            else
                throw new InvalidOperationException(
                    $"AssetRef field '{fields[i].Name}' on {GetType().Name} is null. " +
                    "Initialize it with Texture(), Sound(), Music(), Font(), or Atlas().");
        }

        return Interlocked.CompareExchange(ref _cachedRefs, refs, null) ?? refs;
    }

    /// <summary>
    /// Returns the deduplicated set of <see cref="RefCountKey"/>s for this manifest.
    /// Computed once from <see cref="GetAll"/> and cached for the lifetime of the instance,
    /// so <see cref="AssetCache.PreloadAsync"/> and <see cref="AssetCache.Unload"/> can
    /// iterate unique keys without allocating on every call.
    /// </summary>
    internal RefCountKey[] GetUniqueKeys()
    {
        var keys = Volatile.Read(ref _cachedUniqueKeys);
        if (keys is not null) return keys;

        var refs = GetAll();
        var set = new HashSet<RefCountKey>(refs.Count);
        for (var i = 0; i < refs.Count; i++)
            set.Add(refs[i].RefKey);

        keys = [.. set];
        return Interlocked.CompareExchange(ref _cachedUniqueKeys, keys, null) ?? keys;
    }

    // The walk up the hierarchy reads each base class's private members through Type.BaseType,
    // which the analyzer can't follow. Every class it visits derives from AssetManifest, so the
    // annotation on AssetManifest has already preserved them.
    [UnconditionalSuppressMessage("Trimming", "IL2075",
        Justification = "Every type walked derives from AssetManifest, whose annotation preserves its members.")]
    private static FieldInfo[] GetCachedFields(
        [DynamicallyAccessedMembers(ManifestMembers)]
        Type manifestType)
    {
        lock (_fieldCacheLock)
        {
            if (_fieldCache.TryGetValue(manifestType, out var existing))
                return existing;

            List<string>? strayProps = null;
            List<FieldInfo>? assetRefFields = null;
            List<string>? mutableNames = null;

            var current = manifestType;
            while (current is not null && current != typeof(AssetManifest))
            {
                var properties = current.GetProperties(
                    BindingFlags.Public | BindingFlags.NonPublic |
                    BindingFlags.Instance | BindingFlags.DeclaredOnly);

                foreach (var prop in properties)
                {
                    if (prop.PropertyType.IsGenericType &&
                        prop.PropertyType.GetGenericTypeDefinition() == typeof(AssetRef<>))
                    {
                        (strayProps ??= []).Add(prop.Name);
                    }
                }

                var fields = current.GetFields(
                    BindingFlags.Public | BindingFlags.NonPublic |
                    BindingFlags.Instance | BindingFlags.DeclaredOnly);

                foreach (var field in fields)
                {
                    if (!field.FieldType.IsGenericType ||
                        field.FieldType.GetGenericTypeDefinition() != typeof(AssetRef<>))
                        continue;

                    (assetRefFields ??= []).Add(field);

                    if (!field.IsInitOnly)
                        (mutableNames ??= []).Add(field.Name);
                }

                current = current.BaseType;
            }

            if (strayProps is not null)
            {
                throw new InvalidOperationException(
                    $"AssetManifest subclass '{manifestType.Name}' declares AssetRef<> as " +
                    $"{(strayProps.Count == 1 ? "a property" : "properties")} " +
                    $"({string.Join(", ", strayProps)}). Use readonly fields instead — " +
                    "properties allocate a new AssetRef on each access and are not discovered by PreloadAsync.");
            }

            if (mutableNames is not null)
            {
                throw new InvalidOperationException(
                    $"AssetManifest subclass '{manifestType.Name}' declares non-readonly AssetRef<> " +
                    $"{(mutableNames.Count == 1 ? "field" : "fields")} " +
                    $"({string.Join(", ", mutableNames)}). Mark them readonly to prevent " +
                    "accidental reassignment after preloading.");
            }

            FieldInfo[] result = assetRefFields is not null ? [.. assetRefFields] : [];
            _fieldCache[manifestType] = result;
            return result;
        }
    }

    internal static void ClearFieldCache()
    {
        lock (_fieldCacheLock)
        {
            _fieldCache.Clear();
        }
    }
}