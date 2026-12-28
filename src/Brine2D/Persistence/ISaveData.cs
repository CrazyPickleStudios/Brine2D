using System.Diagnostics.CodeAnalysis;

namespace Brine2D.Persistence;

/// <summary>
/// Stores small pieces of game data (high scores, settings, progress) between runs.
/// Each value is saved under a key and serialized as JSON.
/// </summary>
/// <remarks>
/// Keys are used as file names, so they must not contain path separators or characters that are
/// invalid in file names. The rules are the Windows ones on every platform (so <c>&lt; &gt; : " | ? *</c>,
/// control characters, trailing dots or spaces and reserved names such as <c>CON</c> are rejected), which
/// keeps saves portable between operating systems. Writes are atomic: a failed save never leaves a
/// half-written file behind.
/// </remarks>
public interface ISaveData
{
    /// <summary>
    /// Returns true when a value has been saved under <paramref name="key"/>.
    /// </summary>
    bool Exists(string key);

    /// <summary>
    /// Saves <paramref name="value"/> under <paramref name="key"/>, replacing any existing value.
    /// </summary>
    /// <exception cref="ArgumentException">If <paramref name="key"/> is not a valid key.</exception>
    /// <exception cref="IOException">If the value could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">If the save location is not writable.</exception>
    void Save<T>(string key, T value);

    /// <summary>
    /// Saves <paramref name="value"/> under <paramref name="key"/> like <see cref="Save{T}"/>, but reports a
    /// disk failure (a full disk, a read-only folder, a locked file) by returning false instead of throwing,
    /// so a failed save does not crash the game.
    /// </summary>
    /// <returns>True when the value was saved; false when it could not be written.</returns>
    /// <exception cref="ArgumentException">If <paramref name="key"/> is not a valid key. That is a bug in the
    /// calling code, so it is not swallowed.</exception>
    bool TrySave<T>(string key, T value)
    {
        try
        {
            Save(key, value);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Loads the value saved under <paramref name="key"/>.
    /// </summary>
    /// <returns>
    /// True when a value was read; false when nothing is saved under the key or the saved file
    /// could not be read as <typeparamref name="T"/>.
    /// </returns>
    bool TryLoad<T>(string key, [NotNullWhen(true)] out T? value);

    /// <summary>
    /// Loads the value saved under <paramref name="key"/>, or returns <paramref name="defaultValue"/>
    /// when nothing is saved or the saved file could not be read.
    /// </summary>
    T Load<T>(string key, T defaultValue);

    /// <summary>
    /// Deletes the value saved under <paramref name="key"/>.
    /// </summary>
    /// <returns>True when a value was deleted; false when nothing was saved under the key.</returns>
    bool Delete(string key);
}
