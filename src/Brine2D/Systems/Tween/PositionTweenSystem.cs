using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Query;
using Brine2D.ECS.Systems;
using Brine2D.UI;

namespace Brine2D.Systems.Tween;

/// <summary>
/// Advances every <see cref="PositionTweenComponent"/> and writes the result to the entity's
/// <see cref="TransformComponent"/>.
/// </summary>
public class PositionTweenSystem : UpdateSystemBase
{
    private WeakReference<IEntityWorld>? _queryWorld;
    private CachedEntityQuery<PositionTweenComponent>? _query;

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
            _query = world.CreateCachedQuery<PositionTweenComponent>().Build();
            _queryWorld = new WeakReference<IEntityWorld>(world);
        }

        var deltaTime = (float)gameTime.DeltaTime;

        foreach (var (entity, tween) in _query)
        {
            if (!entity.TryGetComponent<TransformComponent>(out var transform))
                continue;

            if (!tween.Advance(deltaTime, transform.LocalPosition, out var position))
                continue;

            transform.LocalPosition = position;

            if (!tween.IsComplete || tween.LoopMode != UITweenLoopMode.Once)
                continue;

            tween.OnComplete?.Invoke();

            if (tween.DestroyOnComplete)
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
