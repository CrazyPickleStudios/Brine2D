namespace Brine2D.Assets;

/// <summary>
/// Resolves asset file paths so loading does not depend on the process working directory.
/// </summary>
internal static class AssetPaths
{
    /// <summary>
    /// Returns <paramref name="path"/> unchanged when it is rooted; otherwise combines it with
    /// <see cref="AppContext.BaseDirectory"/>, where build-copied assets live.
    /// </summary>
    internal static string Resolve(string path) => Resolve(path, AppContext.BaseDirectory);

    internal static string Resolve(string path, AssetOptions? options)
        => Resolve(path, options?.EffectiveBasePath ?? AppContext.BaseDirectory);

    internal static string Resolve(string path, string baseDirectory)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentException.ThrowIfNullOrEmpty(baseDirectory);

        return Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path);
    }
}
