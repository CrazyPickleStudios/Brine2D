using System.Diagnostics.CodeAnalysis;
using Brine2D.Engine;

namespace Brine2D.Hosting;

/// <summary>
/// Fluent builder for registering scenes.
/// </summary>
/// <remarks>
/// Scene registration is optional. Scenes can be loaded without explicit registration,
/// but registering scenes is recommended for:
/// - Self-documentation (shows available scenes in Program.cs)
/// - Startup validation (ensures scenes can be resolved)
/// - Slightly better performance (DI container caches type info)
/// </remarks>
public sealed class SceneBuilder
{
    private readonly GameApplicationBuilder _appBuilder;

    internal SceneBuilder(GameApplicationBuilder appBuilder)
    {
        _appBuilder = appBuilder ?? throw new ArgumentNullException(nameof(appBuilder));
    }

    /// <summary>
    /// Registers a scene, including startup-time dependency validation.
    /// </summary>
    public SceneBuilder Add<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TScene>() where TScene : Scene
    {
        _appBuilder.AddScene<TScene>();
        return this;
    }

    /// <summary>
    /// Registers a scene by type, including startup-time dependency validation. Use
    /// <see cref="Add{TScene}"/> when the type is known at compile time.
    /// </summary>
    /// <exception cref="ArgumentException">The type does not inherit from <see cref="Scene"/>.</exception>
    public SceneBuilder Add([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type sceneType)
    {
        _appBuilder.AddScene(sceneType);
        return this;
    }

    /// <summary>
    /// Registers multiple scenes by type.
    /// </summary>
    [Obsolete("Chain Add<TScene>() instead, or call Add(Type) for each type. AddRange will be removed in 3.0.")]
    [RequiresUnreferencedCode("Types passed in an array can't be tracked by the trimmer. Use Add<TScene>() or Add(Type) instead.")]
    public SceneBuilder AddRange(params ReadOnlySpan<Type> sceneTypes)
    {
        foreach (var sceneType in sceneTypes)
        {
            ArgumentNullException.ThrowIfNull(sceneType, nameof(sceneTypes));
            if (!typeof(Scene).IsAssignableFrom(sceneType))
                throw new ArgumentException($"Type {sceneType.Name} does not inherit from Scene", nameof(sceneTypes));
        }

        foreach (var sceneType in sceneTypes)
            _appBuilder.AddScene(sceneType, skipTypeCheck: true);

        return this;
    }
}