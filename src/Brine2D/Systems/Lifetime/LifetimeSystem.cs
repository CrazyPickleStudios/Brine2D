using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Query;
using Brine2D.ECS.Systems;

namespace Brine2D.Systems.Lifetime;

/// <summary>
/// Advances every <see cref="LifetimeComponent"/> and destroys entities whose lifetime has run out.
/// </summary>
public class LifetimeSystem : UpdateSystemBase
{
    private WeakReference<IEntityWorld>? _queryWorld;
    private CachedEntityQuery<LifetimeComponent>? _query;

    /// <inheritdoc />
    public override int UpdateOrder => SystemUpdateOrder.Update;

    /// <inheritdoc />
    public override void Update(IEntityWorld world, GameTime gameTime)
    {
        if (_query == null ||
            !_queryWorld!.TryGetTarget(out var cachedWorld) ||
            cachedWorld != world)
        {
            _query?.Dispose();
            _query = world.CreateCachedQuery<LifetimeComponent>().Build();
            _queryWorld = new WeakReference<IEntityWorld>(world);
        }

        var deltaTime = (float)gameTime.DeltaTime;

        foreach (var (entity, lifetime) in _query)
        {
            lifetime.Elapsed += deltaTime;

            if (lifetime.IsExpired)
                entity.Destroy();
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _query?.Dispose();
            _query = null;
            _queryWorld = null;
        }

        base.Dispose(disposing);
    }
}
