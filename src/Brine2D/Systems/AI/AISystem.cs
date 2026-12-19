using System.Numerics;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.ECS.Components;
using Brine2D.ECS.Query;
using Brine2D.ECS.Systems;
using Brine2D.Systems.Physics;

namespace Brine2D.Systems.AI;

/// <summary>
/// System that processes AI behaviors and applies movement.
/// Supports patrol, chase, flee, and wander behaviors.
/// </summary>
public class AISystem : UpdateSystemBase
{
    public string Name => "AISystem";
    public override int UpdateOrder => 50; 

    private readonly Random _random = new();
    private CachedEntityQuery<AIControllerComponent>? _aiQuery;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _aiQuery?.Dispose();
            _aiQuery = null;
        }
        base.Dispose(disposing);
    }

    public override void Update(IEntityWorld world, GameTime gameTime)
    {
        _aiQuery ??= world.CreateCachedQuery<AIControllerComponent>().Build();
        var deltaTime = (float)gameTime.DeltaTime;

        foreach (var (entity, ai) in _aiQuery)
        {
            var transform = entity.GetComponent<TransformComponent>();
            var physicsBody = entity.GetComponent<PhysicsBodyComponent>();

            if (transform == null || !ai.IsEnabled)
                continue;

            // Update AI behavior
            Vector2 moveDirection = ai.Behavior switch
            {
                AIBehavior.Idle => Vector2.Zero,
                AIBehavior.Patrol => UpdatePatrolBehavior(ai, transform, deltaTime),
                AIBehavior.Chase => UpdateChaseBehavior(ai, transform, world), 
                AIBehavior.Flee => UpdateFleeBehavior(ai, transform, world), 
                AIBehavior.Wander => UpdateWanderBehavior(ai, transform, deltaTime),
                _ => Vector2.Zero
            };

            ai.MoveDirection = moveDirection;

            // Apply velocity directly to physics body
            if (physicsBody != null && moveDirection != Vector2.Zero)
            {
                physicsBody.LinearVelocity = moveDirection * ai.MoveSpeed;
            }
        }
    }

    private Vector2 UpdatePatrolBehavior(AIControllerComponent ai, TransformComponent transform, float deltaTime)
    {
        if (ai.PatrolPoints.Count == 0)
            return Vector2.Zero;

        var currentWaypoint = ai.PatrolPoints[ai.CurrentWaypointIndex];
        var direction = currentWaypoint - transform.Position;
        var distance = direction.Length();

        // Check if reached waypoint
        if (distance < ai.WaypointReachedDistance)
        {
            // Move to next waypoint
            if (ai.LoopPatrol)
            {
                ai.CurrentWaypointIndex = (ai.CurrentWaypointIndex + 1) % ai.PatrolPoints.Count;
            }
            else
            {
                // Ping-pong (not implemented yet - just loop for now)
                ai.CurrentWaypointIndex = (ai.CurrentWaypointIndex + 1) % ai.PatrolPoints.Count;
            }

            return Vector2.Zero; // Pause briefly at waypoint
        }

        return Vector2.Normalize(direction);
    }

    private Vector2 UpdateChaseBehavior(AIControllerComponent ai, TransformComponent transform, IEntityWorld world)
    {
        // Find target
        var target = FindNearestTarget(ai, transform, world); 
        ai.CurrentTarget = target;

        if (target == null)
            return Vector2.Zero;

        var targetTransform = target.GetComponent<TransformComponent>();
        if (targetTransform == null)
            return Vector2.Zero;

        var direction = targetTransform.Position - transform.Position;
        var distance = direction.Length();
        ai.DistanceToTarget = distance;

        // Stop if too close
        if (distance < ai.StopDistance)
            return Vector2.Zero;

        return Vector2.Normalize(direction);
    }

    private Vector2 UpdateFleeBehavior(AIControllerComponent ai, TransformComponent transform, IEntityWorld world)
    {
        // Find target to flee from
        var target = FindNearestTarget(ai, transform, world); 
        ai.CurrentTarget = target;

        if (target == null)
            return Vector2.Zero;

        var targetTransform = target.GetComponent<TransformComponent>();
        if (targetTransform == null)
            return Vector2.Zero;

        var direction = transform.Position - targetTransform.Position; // Opposite of chase
        var distance = direction.Length();
        ai.DistanceToTarget = distance;

        // Only flee if target is in range
        if (distance > ai.DetectionRange)
            return Vector2.Zero;

        return Vector2.Normalize(direction);
    }

    private Vector2 UpdateWanderBehavior(AIControllerComponent ai, TransformComponent transform, float deltaTime)
    {
        ai.WanderTimer -= deltaTime;

        // Change direction periodically
        if (ai.WanderTimer <= 0)
        {
            ai.WanderTimer = ai.WanderChangeInterval;

            // Random direction
            var randomAngle = (float)(_random.NextDouble() * Math.PI * 2);
            var randomDirection = new Vector2(
                MathF.Cos(randomAngle),
                MathF.Sin(randomAngle));

            // Check if we're too far from spawn point
            var distanceFromSpawn = Vector2.Distance(transform.Position, ai.SpawnPosition);
            if (distanceFromSpawn > ai.WanderRadius)
            {
                // Head back towards spawn
                randomDirection = Vector2.Normalize(ai.SpawnPosition - transform.Position);
            }

            ai.MoveDirection = randomDirection;
        }

        return ai.MoveDirection;
    }

    private Entity? FindNearestTarget(AIControllerComponent ai, TransformComponent transform, IEntityWorld world)
    {
        var targets = world.GetEntitiesByTag(ai.TargetTag); 
        Entity? nearestTarget = null;
        float nearestDistance = float.MaxValue;

        foreach (var target in targets)
        {
            var targetTransform = target.GetComponent<TransformComponent>();
            if (targetTransform == null)
                continue;

            var distance = Vector2.Distance(transform.Position, targetTransform.Position);

            // Check if in detection range and closer than previous nearest
            if (distance < ai.DetectionRange && distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestTarget = target;
            }
        }

        return nearestTarget;
    }
}