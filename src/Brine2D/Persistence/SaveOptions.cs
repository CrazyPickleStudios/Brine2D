using System.Text.Json;

namespace Brine2D.Persistence;

/// <summary>
/// Configuration options for <see cref="ISaveData"/>.
/// </summary>
public sealed class SaveOptions
{
    /// <summary>
    /// Folder the save files are written to. When null, a per-user folder named after
    /// <see cref="ApplicationName"/> inside the platform's application data folder is used.
    /// </summary>
    public string? Directory { get; set; }

    /// <summary>
    /// Name used for the default save folder. When null, the entry assembly's name is used.
    /// Ignored when <see cref="Directory"/> is set.
    /// </summary>
    public string? ApplicationName { get; set; }

    /// <summary>
    /// JSON settings used to read and write save files. When null, indented output with
    /// public fields included is used.
    /// </summary>
    public JsonSerializerOptions? SerializerOptions { get; set; }

    /// <summary>
    /// Resolves the folder save files are written to.
    /// </summary>
    public string ResolveDirectory()
    {
        if (!string.IsNullOrWhiteSpace(Directory))
            return Path.GetFullPath(Directory);

        var name = ApplicationName;
        if (string.IsNullOrWhiteSpace(name))
            name = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name;
        if (string.IsNullOrWhiteSpace(name))
            name = "Brine2D";

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            name);
    }
}
