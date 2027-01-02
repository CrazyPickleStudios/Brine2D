using System.Diagnostics.CodeAnalysis;
namespace Brine2D.Engine;

/// <summary>
/// Carries the fallback scene type registered via
/// <see cref="Hosting.GameApplicationBuilder.UseFallbackScene{T}"/>.
/// Defaults to <see cref="DefaultFallbackScene"/>.
/// Consumed by <see cref="SceneManager.RaiseSceneLoadFailedIfPending"/>.
/// </summary>
internal sealed class FallbackSceneConfiguration(
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type fallbackSceneType)
{
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    internal Type FallbackSceneType { get; } = fallbackSceneType;
}