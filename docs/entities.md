---
title: Entities
nav_order: 12
---

# Entities

The optional `UniSplines.Entities` assembly lets entities follow splines and lets your jobs query them. It compiles when `com.unity.entities` 1.0.0 or newer is in the project (through the `UNISPLINES_ENTITIES` define) and is skipped otherwise. Entities Graphics is not needed. It is tested with `com.unity.entities` 1.5.0 only.

## Two ways to get a spline into the ECS world

| Path | How | Use it for |
|---|---|---|
| Baked | A baker on `SplineContainer` stores the points and settings in a blob (`BakedSpline`). A system builds a `NativeSpline` when the entity appears and disposes it when the entity goes. | Splines in a subscene. |
| Hybrid | `SplineContainerLink.CreateEntity(entityManager, container)` makes an entity whose `SplineRef` mirrors the live `SplineContainer`. | Splines that you edit at runtime with the normal components. |

Both give the entity a `SplineRef` component. A baked spline in local space follows its entity's `LocalToWorld`.

## Following

```csharp
var splineEntity = em.CreateEntity(typeof(BakedSpline));
em.SetComponentData(splineEntity, new BakedSpline { Blob = SplineBlob.Create(container, Allocator.Persistent) });
var car = em.CreateEntity(typeof(SplineFollow), typeof(LocalTransform));
em.SetComponentData(car, SplineFollow.Create(splineEntity, 12f, FollowWrap.Loop));
```

| `SplineFollow` field | Type | Meaning |
|---|---|---|
| `Spline` | `Entity` | The entity that has the `SplineRef`. |
| `Speed` | `float` | World units per second. |
| `Duration` | `float` | Seconds for the whole clip. Used instead of `Speed` when above 0. |
| `Wrap` | `FollowWrap` | `Default`, `Loop` or `PingPong`. |
| `Direction` | `int` | 1 forward, -1 backward. Changes on a ping-pong. |
| `Distance` | `double` | Distance from the clip start. |
| `ClipFrom`, `ClipTo` | `double` | The clip range. `Create` sets 0 and 1. |
| `Offset` | `float2` | Offset in the sample's right and up directions. |

`SplineFollowSystem` runs in `SimulationSystemGroup` before `TransformSystemGroup` and writes `LocalTransform`.

A `SplineMover` on a GameObject in a subscene bakes to a `SplineFollow`. Only simple movers bake: `Transform` physics mode, face direction on, all position and rotation axes applied, no scale, no rotation offset, no 2D mode, no local-pose retention, and no speed, offset or rotation modifier entries. Others are skipped. A baked mover is a world-space entity with no `Parent`. In `Time` mode it bakes `Duration`.

## Querying from jobs

`SplineRef` has `IsCreated`, `Length`, `Evaluate`, `EvaluatePosition`, `EvaluateAtDistance`, `GetDistance`, `GetPercent`, `Travel`, `Project` and `ProjectNear`. Read it through a `ComponentLookup<SplineRef>`. The full example, with the system that schedules it, is in `Tests/Entities/NearestOnSplineExample.cs`:

```csharp
public struct NearestOnSpline : IComponentData
{
    public Entity Spline;
    public float LookAhead;
    public double Percent;
    public float3 Target;
}

[BurstCompile]
public partial struct NearestOnSplineJob : IJobEntity
{
    [ReadOnly] public ComponentLookup<SplineRef> Splines;

    void Execute(ref NearestOnSpline nearest, in LocalTransform transform)
    {
        if (!Splines.TryGetComponent(nearest.Spline, out var spline) || !spline.IsCreated) return;
        var percent = spline.Project(transform.Position);
        nearest.Percent = percent;
        nearest.Target = spline.EvaluatePosition(spline.Travel(percent, nearest.LookAhead));
    }
}
```

## Limits

- Entities with a `SplineFollow` must be root entities.
- A moving baked spline uses the previous frame's transform.
- Only simple movers bake.
- Not tested in a player build.

Timings are on the [performance page](performance.md#entities).
