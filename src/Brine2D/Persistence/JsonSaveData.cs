using System.Diagnostics.CodeAnalysis;
using System.Buffers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Brine2D.Persistence;

/// <summary>
/// <see cref="ISaveData"/> implementation that stores each key as a JSON file in a folder.
/// </summary>
public sealed class JsonSaveData : ISaveData
{
    private const string Extension = ".json";

    // The Windows set on every platform, so a save written on Linux or macOS can be copied to Windows.
    private static readonly SearchValues<char> InvalidKeyChars = SearchValues.Create(
        "<>:\"/\\|?*" + string.Concat(Enumerable.Range(0, 32).Select(i => (char)i)));

    private static readonly JsonSerializerOptions DefaultSerializerOptions = new()
    {
        WriteIndented = true,
        IncludeFields = true
    };

    private readonly string _directory;
    private readonly JsonSerializerOptions _serializerOptions;
    private readonly ILogger<JsonSaveData>? _logger;

    public JsonSaveData(SaveOptions options, ILogger<JsonSaveData>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        _directory = options.ResolveDirectory();
        _serializerOptions = options.SerializerOptions ?? DefaultSerializerOptions;
        _logger = logger;
    }

    /// <summary>
    /// The folder save files are written to.
    /// </summary>
    public string Directory => _directory;

    public bool Exists(string key) => File.Exists(GetPath(key));

    public void Save<T>(string key, T value)
    {
        var path = GetPath(key);
        var tempPath = path + ".tmp";

        System.IO.Directory.CreateDirectory(_directory);

        try
        {
            using (var stream = File.Create(tempPath))
            {
                JsonSerializer.Serialize(stream, value, _serializerOptions);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    public bool TrySave<T>(string key, T value)
    {
        try
        {
            Save(key, value);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger?.LogWarning(ex, "Could not write save data '{Key}' to {Directory}", key, _directory);
            return false;
        }
    }

    public bool TryLoad<T>(string key, [NotNullWhen(true)] out T? value)
    {
        var path = GetPath(key);
        value = default;

        if (!File.Exists(path))
            return false;

        try
        {
            using var stream = File.OpenRead(path);
            value = JsonSerializer.Deserialize<T>(stream, _serializerOptions);
            return value is not null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            _logger?.LogWarning(ex, "Could not read save data '{Key}' from {Path}", key, path);
            value = default;
            return false;
        }
    }

    public T Load<T>(string key, T defaultValue) =>
        TryLoad<T>(key, out var value) ? value : defaultValue;

    public bool Delete(string key)
    {
        var path = GetPath(key);
        if (!File.Exists(path))
            return false;

        File.Delete(path);
        return true;
    }

    private string GetPath(string key)
    {
        ValidateKey(key);
        return Path.Combine(_directory, key + Extension);
    }

    private static void ValidateKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (key is "." or ".." ||
            key.EndsWith('.') ||
            key.EndsWith(' ') ||
            key.AsSpan().IndexOfAny(InvalidKeyChars) >= 0 ||
            IsReservedDeviceName(key))
        {
            throw new ArgumentException(
                $"'{key}' is not a valid save key. Keys are used as file names and cannot contain path separators or characters that are invalid in file names on any platform.",
                nameof(key));
        }
    }

    // Windows treats a reserved name with any extension (CON.json) as a device, so the key is rejected everywhere.
    private static bool IsReservedDeviceName(string key)
    {
        var dot = key.IndexOf('.');
        var name = (dot < 0 ? key : key[..dot]).TrimEnd(' ');

        if (name.Length == 3)
            return name.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("NUL", StringComparison.OrdinalIgnoreCase);

        return name.Length == 4 &&
               (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
               name[3] is >= '1' and <= '9';
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
