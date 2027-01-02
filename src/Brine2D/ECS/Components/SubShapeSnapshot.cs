using Brine2D.Physics;

namespace Brine2D.ECS.Components;

/// <summary>
/// The saved settings of a <see cref="SubShape"/>. Callbacks and live physics handles are not saved.
/// </summary>
internal sealed class SubShapeSnapshot
{
    public ShapeDefinition? Definition { get; set; }
    public bool IsTrigger { get; set; }
    public float? Friction { get; set; }
    public float? Restitution { get; set; }
    public int? Layer { get; set; }
    public ulong? CategoryBits { get; set; }
    public ulong? CollisionMask { get; set; }
    public int GroupIndex { get; set; }
    public bool? EnableHitEvents { get; set; }
}
