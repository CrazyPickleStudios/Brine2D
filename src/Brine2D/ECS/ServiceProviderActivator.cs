using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Brine2D.ECS;

/// <summary>
///     Default <see cref="IActivator" /> backed by <see cref="ActivatorUtilities" />.
///     Registered as scoped so each scene scope resolves from the correct DI scope.
/// </summary>
internal sealed class ServiceProviderActivator(IServiceProvider serviceProvider) : IActivator
{
    public IServiceProvider Services => serviceProvider;

    public T CreateInstance<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>() where T : class
    {
        return ActivatorUtilities.CreateInstance<T>(serviceProvider);
    }
}