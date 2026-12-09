---
title: Migration
nav_order: 15
---

# Migration from Dreamteck Splines

UniSplines is an independent implementation. No Dreamteck code is copied. Many method and enum names follow [Dreamteck Splines](https://github.com/Dreamteck/splines) (Apache License 2.0) on purpose, so moving a project is easier. This page maps the names and lists where behaviour differs. There is no importer for Dreamteck scenes, so you rebuild components by hand.

## Component names

| Dreamteck Splines | UniSplines | Notes |
|---|---|---|
| SplineComputer | `SplineContainer` | Holds points and settings. Queries live on it. |
| SplineUser | `SplineConsumer` | Base class of everything that reads a spline. Clip range, modifiers, rebuild hooks. |
| SplineFollower | `SplineMover` | Uniform speed or fixed duration, wrap, start position, events. |
| SplineProjector | `SplineSnapper` | Nearest point to a target, optionally applied to another object. |
| SplinePositioner | `SplineAnchor` | Percent or distance, and trailing another tracer. |
| SplineRenderer | `SplineLine` | Camera-facing ribbon, expanded in the vertex shader. |
| PathGenerator | `SplinePathMesh` | Ribbon with slices and a shape curve. |
| TubeGenerator | `SplineTube` | Sides, caps, revolve. |
| SurfaceGenerator | `SplineSurface` | Outline fill, extrude depth, extrude along a second spline. |
| SplineMesh | `SplineExtrude` | Extrude and place channels, with several channels per component. |
| ParticleController | `SplineParticles` | Emit point and motion type. |
| ObjectController | `SplineObjects` | Instantiated or child objects. `SplineInstances` is a GPU-instanced variant with no game objects. |
| LengthCalculator | `SplineLength` | Length with growing and shrinking events. |
| ObjectBender | `SplineBender` | Bends transforms, meshes, mesh colliders and child splines. |
| SplineMorph | `SplineBlend` | Channels, weights, interpolation, cycle. |
| Node | `SplineNode` | Binds points of several splines to a transform. |
| Polygon and edge colliders | `SplinePolygonCollider2D`, `SplineEdgeCollider2D` | Path and surface modes for the polygon. |
| TextMeshPro controller | `SplineText` | Needs TextMeshPro. |
| SplineTrigger, TriggerGroup | `SplineMarker`, `MarkerGroup` | Stored on the container. |
| Sample modifiers | `OffsetModifier`, `RotationModifier`, `ColorModifier`, `SizeModifier` | Regions with an inner full-strength range. |

New in UniSplines: `SplineWaveform`, `SplineLoft`, `SplineBoxColliders`, `SplineCapsuleColliders`, `SplineInstances`, the `SpeedModifier` and `MeshScaleRegion`, and the optional Entities assembly.

## Type names

| Dreamteck term | UniSplines |
|---|---|
| Hermite / Catmull-Rom with parameterisation 0 to 1 | `SplineType.CatmullRom` with `KnotParameterization` (0 uniform, 0.5 centripetal, 1 chordal) |
| Bézier | `SplineType.Bezier` |
| B-spline | `SplineType.BSpline` |
| Linear | `SplineType.Linear` |
| Sample mode: default | `SampleMode.Parametric` |
| Sample mode: uniform | `SampleMode.Uniform` |
| Sample mode: optimized | `SampleMode.Adaptive`, with one angle setting (`AdaptiveAngle`) |
| Evaluate mode: cached or calculated | `EvaluateMode.Cached` or `Exact` |
| Update modes | `UpdateMode` on the container, `UpdateMethod` on a user |

## Accuracy

- Evaluation and projection run on the curve, not on a cache of samples. Cached variants exist.
- A follower moves by arc length whatever the sample mode. A percent changes meaning with `SampleMode`, and distances never do.
- Distance to parameter has a measured error under 1e-5 of a segment length. See [Mathematics](mathematics.md).
- Meshes above 65 535 vertices switch to 32-bit indices. `IndexFormat` forces a format.

Both packages were timed on the same points. See the [performance page](performance.md#dreamteck-splines).

## What is not applicable

| Dreamteck setting | Why it is absent |
|---|---|
| Direction snapping between cached samples | Evaluation runs on the curve, so there are no cached samples to snap between. |
| Projector "subdivide" setting in accurate mode | Projection searches the curve itself, so it needs no subdivision setting. |
| Rebuild on awake | The native data is always rebuilt when the component is enabled. |
| Line renderer update interval | The line is expanded in the shader, so nothing is rebuilt per frame. The auto orient toggle exists. |

## Calls that moved

| Dreamteck call | UniSplines |
|---|---|
| Evaluate a range into a buffer | `Evaluate(results, from, to, mode)` and `EvaluatePositions(positions, from, to, mode)` on `SplineContainer` and `SplineConsumer`. `NativeSpline` and `SampleBuffer` have the same calls without `mode`. |
| Set both tangents of a point | `SplineContainer.SetPointTangents(index, tangentIn, tangentOut, space)` |
| Sample count and indices inside a clip | `SampleBuffer.GetClippedSampleCount` and `GetSamplingValues` |

## Behaviour that differs

- Points are structs (`ControlPoint`) and the container takes spans, arrays or native arrays. Individual field setters take a `SplineSpace` argument that defaults to world.
- A `SplineConsumer` does not use `Update`. The system calls its `Build`, `PostBuild` and `Run` hooks. See [Scripting](scripting.md) before you port custom users.
- There are no public raw (untransformed) samples. Queries return samples with the transform applied.
- A disabled `SplineContainer` answers every query with defaults. To stop per-frame work, set `UpdateMode.None` and call `Rebuild()` yourself instead of disabling the component.
- Lengths have about 3e-7 relative error, so there is no length resolution setting.
- Multithreading is automatic. `Multithreaded` is a property of mesh generators and of the bender only.
- Closing a spline needs 3 points. A closed spline has no duplicated end point.
- `PlacementRule` is a `ScriptableObject`. The package has `SineRule` and `SpiralRule`.
