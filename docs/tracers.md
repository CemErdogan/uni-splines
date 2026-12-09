---
title: Tracers
nav_order: 5
---

# Tracers

A tracer places a transform on a spline. There are three: `SplineMover` moves along the spline, `SplineSnapper` finds the point nearest to a target, and `SplineAnchor` sits at a fixed place. All three derive from `SplineTracker`, which derives from `SplineConsumer`, so they share the `Spline` field, the clip range and the modifiers.

| Component | Does |
|---|---|
| [`SplineMover`](#splinemover) | Moves an object along the spline. |
| [`SplineSnapper`](#splinesnapper) | Finds the point on the spline nearest to a target. |
| [`SplineAnchor`](#splineanchor) | Keeps an object at a fixed place, or behind another tracer. |

## Components

### SplineMover

![SplineMover](assets/followers.gif)

Use it for anything that travels on a path: cars, enemies on a patrol route or a camera on a rail.

```csharp
var mover = car.AddComponent<SplineMover>();
mover.Spline = spline;
mover.Speed = 10f;
mover.Wrap = FollowWrap.Loop;
mover.StartPosition = 0.25;
mover.UseTriggers = true;
mover.Motion.Offset = new float2(1.5f, 0f);
mover.OnEndReached += m => Debug.Log("lap");
mover.Follow = false;
mover.Move(3f);
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `FollowMode` | `FollowMode` | `Uniform` | `Uniform` moves at `Speed`. `Time` crosses the whole clip in `Duration`. |
| `Speed` | `float` | 1 | World units per second. Never negative. |
| `Duration` | `float` | 10 | Seconds for the clip in `Time` mode. |
| `Wrap` | `FollowWrap` | `Default` | `Default` stops at the end, `Loop` restarts, `PingPong` reverses. |
| `Follow` | `bool` | true | When false the mover does not move by itself. |
| `StartPosition` | `double` | 0 | Start as a percent of the clip, 0 to 1. |
| `StartFromProjection` | `bool` | false | Start at the point nearest to the object instead. |
| `SpeedModifier` | `SpeedModifier` | empty | Regions that add to or multiply the speed. See [Modifiers, triggers, nodes](modifiers-triggers-nodes.md). |

Events: `OnEndReached` and `OnBeginningReached`. `Move(distance)` moves the mover along its direction, also when `Follow` is false.

When the spline changes length, the mover keeps its relative place on the clip. A mover 6 units along a 10-unit spline is 3 units along it after the spline shrinks to 5 units. When you assign another spline or change `ClipFrom` or `ClipTo`, the distance is kept and clamped to the new clip length.

### SplineSnapper

![SplineSnapper](assets/projector.gif)

Use it when something moves freely and you need the closest place on the spline, like the position of a player along a race track.

The snapper projects a target onto the spline and can move another object to that point.

```csharp
var snapper = probe.AddComponent<SplineSnapper>();
snapper.Spline = spline;
snapper.Target = player;
snapper.ApplyTarget = marker;
float3 nearest = snapper.Result.Position;
double percent = snapper.Result.Percent;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Mode` | `EvaluateMode` | `Exact` | `Exact` projects exactly, starting from the last result. `Cached` scans the baked samples. |
| `Target` | `Transform` | none | The object to project. When empty, the snapper's own transform is used. |
| `ApplyTarget` | `Transform` | none | The object that is moved to the nearest point. |

### SplineAnchor

![SplineAnchor](assets/anchor.gif)

Use it for train carriages on one spline, or for a marker that sits at one distance.

The anchor keeps an object at one place, or trails another tracer.

```csharp
var wagon = wagonObject.AddComponent<SplineAnchor>();
wagon.Spline = spline;
wagon.FollowTarget = engineMover;
wagon.FollowOffset = -4f;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Mode` | `PositionMode` | `Percent` | `Percent` or `Distance`. |
| `Position` | `double` | 0 | A percent of the clip, or a distance from the clip start. Not negative. |
| `FollowTarget` | `SplineTracker` | none | Another tracer to trail. An anchor cannot follow itself. |
| `FollowOffset` | `float` | 0 | Distance behind (negative) or ahead of the target along the spline. |

When `FollowTarget` is set, `Position` is not used. Chains of anchors work to a depth of 64.

## Shared settings

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Direction` | `Direction` | `Forward` | Travel direction. A mover flips it when it ping-pongs. |
| `PhysicsMode` | `PhysicsMode` | `Transform` | `Transform`, `Rigidbody` or `Rigidbody2D`. A rigidbody mode needs a body on the object. |
| `Motion` | `MotionSettings` | see below | How the sample is written to the transform. |
| `ApplyDirectionRotation` | `bool` | true | Face the direction of travel. |
| `UseTriggers` | `bool` | false | Fire spline triggers when the tracer crosses them. |
| `MarkerGroup` | `int` | 0 | Index of the marker group to check. `-1` checks all groups. |

Read-only: `Result` (the sample on the spline), `ModifiedResult` (the sample with the modifiers applied), `Distance` (from the clip start) and `IsBatched`.

`SetPercent(percent, checkTriggers, handleJunctions)` and `SetDistance(distance, checkTriggers, handleJunctions)` move the tracer at once. `SwitchSpline(from, to)` moves it to another spline at a junction and returns true when it switched. Events: `OnNode` and `OnMotionApplied`.

### MotionSettings

| Property | Type | Default | Meaning |
|---|---|---|---|
| `ApplyPosition` | `bool3` | all true | Which position axes are written. |
| `ApplyRotation` | `bool3` | all true | Which rotation axes are written. |
| `ApplyScale` | `bool3` | all false | Which scale axes are written. The scale is `BaseScale` times the sample size. |
| `Offset` | `float2` | zero | Offset from the spline in the sample's right (x) and up (y) directions. |
| `RotationOffset` | `float3` | zero | Euler angles in degrees added to the rotation. |
| `BaseScale` | `float3` | one | Scale before the sample size is applied. |
| `Is2D` | `bool` | false | Writes in the XY plane. |
| `RetainLocalPosition` | `bool` | false | Keeps the last offset relative to the spline. |
| `RetainLocalRotation` | `bool` | false | Keeps the last rotation relative to the spline. |
| `VelocityMode` | `VelocityMode` | `Zero` | For rigidbodies: `Zero`, `Preserve`, `Align` or `AlignRealistic`. |

## Batching

Movers and anchors in `Transform` mode run in one Burst job per update phase, and the result is the same as the per-component path. `IsBatched` tells you which path a tracer is on.

| Tracer | Batched when |
|---|---|
| `SplineMover` | `PhysicsMode` is `Transform`. |
| `SplineAnchor` | `PhysicsMode` is `Transform` and `FollowTarget` is empty. |
| `SplineSnapper` | never. |

The sample modifiers and the speed modifier work in both paths. A tracer joins the batch on its first update after it has a spline.

## Triggers

Set `UseTriggers` and optionally `MarkerGroup`. When a tracer moves, every enabled trigger it crossed fires once, in the order it was crossed. Listeners that take a `SplineConsumer` get the tracer. The seam of a closed spline is handled.

- A step longer than the clip fires each trigger at most once.
- A trigger's direction filter (`Forward`, `Backward`, `Both`) is checked against the direction of the move.
- A trigger with `WorkOnce` fires once until `ResetTriggers()` is called on the container.

## Junctions

![SplineNode](assets/junction.gif)

`SplineNode` objects bind points of several splines. When a tracer passes a point that has a node, `OnNode` is raised with the junctions it passed. Each `SplineJunction` has the `PointIndex` on the current spline, the `Percent`, the `Node`, and the `Connection` of another spline and point on the same node. Call `SwitchSpline` to move onto it. The direction is kept, and so is the excess distance when the node is in the middle of the spline. If the forward vectors at the two points face opposite ways, the direction is flipped so the tracer keeps moving away from the junction.

```csharp
mover.OnNode += (tracer, junctions) =>
{
    var j = junctions[0];
    var here = new SplineNode.Connection { Spline = tracer.Spline, PointIndex = j.PointIndex };
    tracer.SwitchSpline(here, j.Connection);
};
```

## Limits

- An anchor with `FollowTarget` stays on its own spline. When its target calls `SwitchSpline`, the anchor jumps to the target's new distance on the old spline. To take a chain through junctions, make each object a mover and switch each one in `OnNode`, as the Train sample does.
- Follow offsets run along the spline axis whatever the travel direction.
- At the end of an open spline a mover with `FollowWrap.Default` stops before `OnNode` runs. `SwitchSpline` there has no excess distance to carry, and the rest of that step is lost. The Train sample moves the car again by the missing part.
- `Wrap` is a setting of the mover, not of the spline. The Train sample sets it after each switch between the closed loop and an open siding.
