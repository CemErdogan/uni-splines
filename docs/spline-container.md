---
title: Spline container
nav_order: 4
---

# Spline container

`SplineContainer` holds the points and settings of one spline and answers queries. Add it from Add Component > UniSplines > Spline Container, from GameObject > UniSplines > Spline, or with `AddComponent<SplineContainer>()`. An object can have only one container. Other components point to it through their `Spline` field.

```csharp
var spline = gameObject.AddComponent<SplineContainer>();
spline.Type = SplineType.Bezier;
spline.SetPoints(points);
CurveSample sample = spline.Evaluate(0.25);
float3 position = spline.EvaluatePosition(0.25);
double after = spline.Travel(0.25, 10f);
CurveSample nearest = spline.Project(playerPosition);
```

## Settings

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Type` | `SplineType` | `CatmullRom` | Spline type. |
| `Space` | `SplineSpace` | `Local` | `Local` follows the transform, `World` ignores it. |
| `SampleMode` | `SampleMode` | `Parametric` | What a percent means. See [Concepts](concepts.md). |
| `SampleRate` | `int` | 10 | Baked samples per segment. At least 1. |
| `AdaptiveAngle` | `float` | 5 | Degrees between samples in `Adaptive` mode. Clamped to 0.01 to 180. |
| `Closed` | `bool` | false | Closes the spline. `Close()` also welds a duplicate last point. |
| `KnotParameterization` | `float` | 0.5 | Catmull-Rom alpha, 0 to 1. |
| `LinearAverageDirection` | `bool` | false | Averaged forward vector at corners of a linear spline. |
| `Is2D` | `bool` | false | Keeps points and frames in the XY plane. |
| `RefineArcLength` | `bool` | false | Adds one Newton step to every distance lookup. |
| `BakeSamples` | `bool` | true | Bakes samples for consumers. |
| `FrameMode` | `FrameMode` | `Interpolated` | `MinimalTwist` carries the frame with the least rotation. |
| `UpdateMode` | `UpdateMode` | `Update` | When the container rebuilds. |
| `ValueEase` | `AnimationCurve` | none | Remaps the size and colour blend between two points. |
| `NormalEase` | `AnimationCurve` | none | Remaps the normal blend between two points. |
| `Color`, `AlwaysDraw`, `DrawThickness` | | white, false, 1 | Editor drawing. |

Read-only: `Length`, `PointCount`, `Version` (goes up on every rebuild that changed something), `Native`, `SubscriberCount`, `GetSubscriber(index)` and `IsSubscribed(consumer)`.

## Queries

| Method | Returns | Notes |
|---|---|---|
| `Evaluate(percent, mode)` | `CurveSample` | `mode` is `EvaluateMode.Exact` (default) or `Cached`. |
| `EvaluatePosition(percent, mode)` | `float3` | Position only. |
| `EvaluateAtPoint(index)`, `EvaluatePositionAtPoint(index)` | `CurveSample`, `float3` | At a control point. |
| `Evaluate(percents, samples, mode)` | void | Batch version. Takes spans or `NativeArray`. |
| `Evaluate(results, from, to, mode)` | void | Fills the buffer with samples evenly spaced in percent. The buffer length is the count. |
| `EvaluatePositions(...)` | void | The same two batch forms, positions only. |
| `EvaluateUniform(from, to, samples)` | void | Samples at equal distances over the range. |
| `EvaluateAtDistance(distances, samples)`, `EvaluatePositionsAtDistance(...)` | void | Batch lookup in world units. |
| `CalculateLength(from, to)` | `float` | World length of a range. |
| `GetDistance(percent)`, `GetPercent(distance)` | `double` | Convert between percent and distance from the start. |
| `Travel(start, distance, direction)` | `double` | Percent after moving a distance. Closed splines wrap. Has an overload with `out float moved`. |
| `Project(position, from, to, mode)` | `CurveSample` | Nearest point on the range. Has `out` and batch overloads. |
| `ProjectNear(position, previousPercent, from, to)` | `CurveSample` | Projection that starts from the last result. Use it for moving objects. |
| `Raycast(out hit, out hitPercent, layerMask, resolution, from, to, triggers)` | `bool` | First physics hit along the spline. |
| `RaycastAll(hits, hitPercents, layerMask, ...)` | `int` | All hits in order along the spline. Takes spans or arrays. |
| `GetSamples(buffer)` | void | Copies the baked samples into a `SampleBuffer`. |

- In the range forms, `from` and `to` come before `mode`. To pass only the mode, name it: `Evaluate(results, mode: EvaluateMode.Cached)`.
- `Travel` and `GetPercent` use arc length whatever the sample mode.
- `Project` is exact by default. `Cached` scans the baked samples, which is faster and approximate.
- A plain `Project` can flip between two equally near branches. `ProjectNear` does not.
- `Raycast` casts line segments along the spline. Raise `resolution` to cast more segments.

## Points

| Method | Meaning |
|---|---|
| `GetPoint(index, space)`, `SetPoint(index, point, space)` | One point. `space` defaults to `SplineSpace.World`. |
| `GetPoints(span or NativeList, space)`, `SetPoints(points, space)` | All points. Setters take a span, an array or a `NativeArray`. `GetPointsArray(space)` allocates a new array on every call. |
| `AddPoint`, `InsertPoint(index, point, space)`, `RemovePoint(index)` | Change the point count. |
| `GetPointPosition`, `SetPointPosition`, and the same pairs for `TangentIn`, `TangentOut`, `Normal`, `Size` and `Color` | Single fields. Color has no space argument. |
| `SetPointTangents(index, tangentIn, tangentOut, space)` | Both tangents in one call. |
| `GetPointPercent(index)` | Percent of a control point. |
| `PercentToPointIndex(percent, direction)` | Index of the control point at or before the percent (`Forward`) or at or after it (`Backward`). |

With `Space = Local`, positions passed with `SplineSpace.World` are converted.

## Operations

| Method | Meaning |
|---|---|
| `Close()` | Closes the spline and welds a last point that sits on the first. Returns false when fewer than 3 points would remain. |
| `Break()`, `Break(at)` | Opens a closed spline at the first point or at an index. |
| `Reverse()` | Reverses the point order. The shape stays. |
| `ConvertToBezier()` | Converts a Catmull-Rom spline to Bézier handles. The shape stays. |
| `Split(percent, destination)` | Splits an open spline in two and writes the second part into `destination`. On a closed spline it opens the spline at that point. Does nothing at the end of an open spline. |
| `Merge(other, thisEnd, otherEnd, weld)` | Appends another spline at `SplineOps.Endpoint.Start` or `End` of each. |

Insert and split keep the shape exactly only for Bézier and linear splines. On Catmull-Rom and B-spline the shape changes slightly, and breaking a closed one changes the two end segments. Lower-level versions of these operations are in `SplineOps` and `SplinePrimitives`. See [Scripting](scripting.md).

## Subscribers

Every `SplineConsumer` registers with its container, and the container tells it to rebuild when the version changes. The container also stores its marker groups and node bindings. See [Modifiers, triggers, nodes](modifiers-triggers-nodes.md).
