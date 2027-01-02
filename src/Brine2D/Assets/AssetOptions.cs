using System.ComponentModel.DataAnnotations;

namespace Brine2D.Assets;

/// <summary>
/// Configuration for the asset loader: preload parallelism and teardown behaviour.
/// </summary>
public class AssetOptions
{
    /// <summary>
    /// Maximum degree of parallelism for <see cref="IAssetLoader.PreloadAsync"/>.
    /// Asset loading is I/O-bound (disk reads, decode, GPU upload), so a value above
    /// <see cref="Environment.ProcessorCount"/> is usually beneficial.
    /// <see langword="null"/> (default) uses <c>Environment.ProcessorCount * 2</c>, capped at 32.
    /// </summary>
    [Range(1, 128, ErrorMessage = "MaxPreloadParallelism must be between 1 and 128 if specified.")]
    public int? MaxPreloadParallelism { get; set; }

    /// <summary>
    /// Folder that relative asset paths resolve against when files are opened: textures, sounds,
    /// music, fonts, tilemaps, Aseprite files and texture-atlas inputs. <see langword="null"/>
    /// (default) uses <see cref="AppContext.BaseDirectory"/>, where build-copied assets live.
    /// A relative value is itself resolved against <see cref="AppContext.BaseDirectory"/>.
    /// Rooted asset paths ignore this setting.
    /// </summary>
    public string? BasePath { get; set; }

    internal string EffectiveBasePath
        => string.IsNullOrWhiteSpace(BasePath)
            ? AppContext.BaseDirectory
            : Path.GetFullPath(BasePath, AppContext.BaseDirectory);

    internal int EffectiveParallelism
        => MaxPreloadParallelism ?? Math.Min(Environment.ProcessorCount * 2, 32);

    // Mirrors the attributes above without reflection, so it works in trimmed and AOT builds.
    internal void Validate(ICollection<string> errors)
    {
        if (MaxPreloadParallelism is < 1 or > 128)
            errors.Add("MaxPreloadParallelism must be between 1 and 128 if specified.");
    }
}