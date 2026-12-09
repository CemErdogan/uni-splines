---
title: Concepts
nav_order: 3
---

# Concepts

## Component layout

Use one GameObject for each job. The spline is the parent, and each component that builds something from it goes on its own child:

```
Spline      SplineContainer
  Extrude   SplineExtrude
  Line      SplineLine
```

![The Spline object with two children, and the SplineExtrude inspector](assets/editor-hierarchy.png)

Drag the parent into the child's `Spline` field. It isn't filled in for you.

A GameObject has one `MeshFilter` and one `MeshRenderer`, so two mesh generators on the same object would collide. On separate children each has its own material and settings, and you can delete it without touching the spline.

`SplineBlend` changes the points of the spline, so it goes on the same object as the `SplineContainer`. So do your own scripts that write points, such as `Trail` in the Basics sample. A `SplineMover` goes on the object that moves. It doesn't have to be a child of the spline.

## Points

![Spline types](assets/types.png)

A spline is a list of `ControlPoint` values and a `SplineType`.

| `ControlPoint` field | Type | Default | Meaning |
|---|---|---|---|
| `Position` | `float3` | the constructor argument | Point position. |
| `TangentIn` | `float3` | zero | Offset from the point to the incoming Bézier handle. Used by Bézier splines only. |
| `TangentOut` | `float3` | zero | Offset from the point to the outgoing Bézier handle. Used by Bézier splines only. |
| `Normal` | `float3` | (0, 1, 0) | Authored up direction at the point. |
| `Size` | `float` | 1 | Scale value that generators and tracers can read. |
| `Color` | `Color` | white | Colour value that generators can read. |
| `Mode` | `TangentMode` | `Mirrored` | How the two tangents depend on each other. |

`SetTangentIn` and `SetTangentOut` update the other tangent: `Mirrored` sets it to the opposite vector, `Free` keeps its own length and mirrors only the direction, and `Broken` leaves it alone.

| `SplineType` | Passes through the points | Notes |
|---|---|---|
| `CatmullRom` (default) | yes | `KnotParameterization` is the exponent alpha: 0 uniform, 0.5 centripetal (default), 1 chordal. |
| `Bezier` | yes, with handles from `TangentIn` and `TangentOut` | A segment whose two handles are zero is a constant-speed straight line. |
| `BSpline` | no, except at the ends of an open spline | Uniform cubic B-spline. |
| `Linear` | yes | Straight segments. With `LinearAverageDirection`, the forward vector at a corner is the average of the two neighbouring segments. |

A closed spline needs at least 3 points (`Close()` returns false otherwise) and has no duplicated end point. `Is2D` flattens the points to the XY plane and uses the plane normal as the up vector.

## Parameters

A parameter, called a percent in the API, runs from 0 to 1 and is a `double`. Its meaning depends on `SampleMode`:

| `SampleMode` | A percent of 0.5 is | Baked samples |
|---|---|---|
| `Parametric` (default) | halfway in point index | `SampleRate` samples per segment, uniform in the segment parameter |
| `Uniform` | halfway in arc length | equal arc length |
| `Adaptive` | halfway in point index | between 1 and `SampleRate` samples per segment, chosen so the control polygon turns at most `AdaptiveAngle` degrees (default 5) between samples |

`Evaluate`, `Travel`, `CalculateLength`, `GetDistance`, `GetPercent` and `Project` all use this meaning. For constant speed in any sample mode, use distances: `GetDistance`, `GetPercent`, `Travel` and the `AtDistance` batch calls work in world units. A closed spline wraps a percent outside 0 to 1. An open spline clamps it.

## Spaces

`SplineContainer.Space` is `Local` (default) or `World`. A local spline follows the transform of its object. A world spline ignores it. Changing `Space` converts the stored points, so the shape stays.

Scale is baked into the points, so lengths are world lengths. Moving or rotating a local spline does not touch the arc-length tables. Changing the scale is a full rebuild.

## Rebuild model

Edits are deferred. Setting a point or a property marks the container dirty, and an internal system rebuilds it once per frame. The system runs after `Update`, after `FixedUpdate` and after `LateUpdate`. A query on a dirty container rebuilds it first, so reads always see the latest writes.

| `UpdateMode` | Meaning |
|---|---|
| `Update` (default) | Rebuild in the Update phase. |
| `FixedUpdate` | Rebuild in the FixedUpdate phase. |
| `LateUpdate` | Rebuild in the LateUpdate phase. |
| `All` | Rebuild in every phase. |
| `None` | No automatic rebuild. Call `Rebuild()` or `RebuildImmediate()`. Queries still rebuild a dirty container before they answer. |

`Rebuild()` marks the container dirty. `RebuildImmediate()` rebuilds now. A `SplineConsumer` has its own `UpdateMethod` for its per-frame `Run`, and it rebuilds when the container's `Version` changes while `AutoRebuild` is on.

Moving one point rebuilds only the affected segments: 2 for Bézier and linear, 4 for Catmull-Rom and B-spline. When two or more dirty splines have at least 50 samples each, the rebuilds run as jobs. Only `SplineMeshGenerator` and `SplineBender` have a `Multithreaded` property. Costs per step are on the [performance page](performance.md#the-update-step).

Outside play mode the system calls `Run` only for consumers whose `RunsInEditMode` is true, such as the mesh generators. In play mode, point edits live in native memory and are copied back to the serialized array when the component is disabled or serialized.

## Clip ranges

`ClipRange` has `From` and `To` in the container's percent space. Every `SplineConsumer` has a clip, and its queries take percents inside the clip: `consumer.Evaluate(0)` is the clip start and `consumer.Evaluate(1)` is the clip end. `ClipPercent` and `UnclipPercent` convert. On a closed spline, `From` greater than `To` makes a clip that wraps over the seam (`Wraps` is true). On an open spline a wrapping clip has no length. Set both ends with `SetClipRange` so the consumer rebuilds once.

A `SplineConsumer` answers `Evaluate`, `EvaluatePosition`, `EvaluateAtPoint`, `EvaluateUniform`, `EvaluatePositions`, `CalculateLength`, `Travel`, `Project`, `Raycast` and `RaycastAll` in clip space. In the range fills `Evaluate(results, from, to, mode)` and `EvaluatePositions(positions, from, to, mode)`, `from` and `to` come before `mode`. Pass `mode:` by name if you keep the defaults for both.

## Samples

A container bakes samples when `BakeSamples` is on (default). Mesh generators, the bender and the colliders read them. A `CurveSample` holds `Position`, `Forward`, `Up`, `Size`, `Color` and `Percent`, with `Right` and `Rotation` computed from them. `CurveSample.Lerp` blends two samples.

A consumer builds its own sample list from the baked samples, cut to its clip range, with modifiers applied. `SampleCount` and `GetSample` read it. `EvaluateMode.Cached` interpolates baked samples linearly. Exact evaluation is the default and costs about the same, so leave it.

`SampleBuffer` is a standalone copy of a container's samples with its own clip range and the same queries. Fill it with `container.GetSamples(collection)` and dispose it when done.

## Frames

![Frame modes](assets/frames.png)

`FrameMode.Interpolated` (default) blends the authored normals of the two points of a segment and makes the result perpendicular to the forward vector. `FrameMode.MinimalTwist` carries the frame along the curve with the least rotation and adds roll so it still matches the authored normal at every point. It costs more than interpolated frames, see [performance](performance.md#evaluation). `ValueEase` and `NormalEase` curves change how size, colour and normals blend between two points. See the [mathematics page](mathematics.md).

Minimal-twist frames are less accurate near cusps (0.03 to 0.08 rad) and still jump at tangent corners, such as linear splines and broken Bézier points. Mesh generators duplicate rings at corners.

## Zero-allocation rules

- Queries are direct Burst calls.
- Per-element work, such as movers, particles, instances and vertices, goes through batch calls. These take `ReadOnlySpan`, `Span` or `NativeArray` arguments and never allocate.
- Components keep persistent native buffers and reused lists. Do not create lists or arrays in `Update` to feed them.
- In your own `SplineConsumer` subclasses, do not add an `Update` method. Override `Build`, `PostBuild` or `Run`. See [Scripting](scripting.md).
- The editor itself allocates every frame, so check allocations in a player or with a recorder window.

The [performance page](performance.md#allocations-per-operation) lists the allocation tests.
