using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Query;
using Brine2D.ECS.Systems;
using Brine2D.Rendering;

namespace Brine2D.Systems.Rendering;

public class ShapeRenderSystem : RenderSystemBase, IDisposable
{
    private CachedEntityQuery<ShapeComponent, TransformComponent>? _query;
    private readonly List<(Entity Entity, ShapeComponent Shape, TransformComponent Transform)> _sortBuffer = new();

    public override int RenderOrder => SystemRenderOrder.Sprites;

    public override void Render(IEntityWorld world, IRenderer renderer, GameTime gameTime)
    {
        _query ??= world.CreateCachedQuery<ShapeComponent, TransformComponent>()
            .OnlyEnabled()
            .Build();

        _sortBuffer.Clear();
        foreach (var (entity, shape, transform) in _query)
            _sortBuffer.Add((entity, shape, transform));

        // Sort by (Layer, OrderInLayer, Entity.Id) so draw order is deterministic regardless
        // of the underlying component pool's (dictionary-based) enumeration order. Entity.Id
        // is a stable tiebreaker, mirroring SpriteComponent's Layer/OrderInLayer semantics.
        _sortBuffer.Sort(static (a, b) =>
        {
            int layerCompare = a.Shape.Layer.CompareTo(b.Shape.Layer);
            if (layerCompare != 0) return layerCompare;

            int orderCompare = a.Shape.OrderInLayer.CompareTo(b.Shape.OrderInLayer);
            if (orderCompare != 0) return orderCompare;

            return a.Entity.Id.CompareTo(b.Entity.Id);
        });

        foreach (var (_, shape, transform) in _sortBuffer)
        {
            var pos = transform.Position;

            switch (shape)
            {
                case RectangleShapeComponent rect:
                    renderer.DrawRectangleFilled(
                        pos.X - rect.Width * 0.5f,
                        pos.Y - rect.Height * 0.5f,
                        rect.Width, rect.Height, rect.FillColor, transform.Rotation);
                    if (rect.OutlineColor is { } rectOutline)
                        renderer.DrawRectangleOutline(
                            pos.X - rect.Width * 0.5f,
                            pos.Y - rect.Height * 0.5f,
                            rect.Width, rect.Height, rectOutline, rect.OutlineThickness, transform.Rotation);
                    break;

                case CircleShapeComponent circle:
                    renderer.DrawCircleFilled(pos, circle.Radius, circle.FillColor);
                    if (circle.OutlineColor is { } circleOutline)
                        renderer.DrawCircleOutline(pos, circle.Radius, circleOutline, circle.OutlineThickness);
                    break;

                case LineShapeComponent line:
                    renderer.DrawLine(
                        pos + line.Start,
                        pos + line.End,
                        line.FillColor,
                        line.OutlineThickness);
                    break;
            }
        }
    }

    public void Dispose()
    {
        _query?.Dispose();
        GC.SuppressFinalize(this);
    }
}