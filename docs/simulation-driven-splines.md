---
title: Simulation-driven splines
nav_order: 11.5
---

# Simulation-driven splines

Use this page when a physics simulation or a script produces a raw polyline every frame and a spline has to follow it: ropes, cables, tentacles, a snake's body. For one-off edits see [Scripting](scripting.md).

## A rope

`SetPolyline` takes the raw vertices and does the rest in one Burst call: it resamples them to evenly spaced control points, smooths them and writes stable point normals.

```csharp
using Unity.Mathematics;
using UnityEngine;
using UniSplines;

public class Rope : MonoBehaviour
{
    public SplineContainer Spline;
    public SplineTube Tube;
    public float3[] Vertices;

    PolylineFit _fit;

    void Awake()
    {
        Spline.Type = SplineType.CatmullRom;
        Spline.SampleMode = SampleMode.Uniform;
        Tube.Spline = Spline;
        _fit = new PolylineFit
        {
            Spacing = 0.25f,
            SmoothPasses = 2,
            Smoothing = 0.5f,
            PinnedEnds = 1,
            Tolerance = 0.001f,
            StartUp = new float3(0f, 1f, 0f)
        };
    }

    void LateUpdate()
    {
        Spline.SetPolyline(Vertices, _fit);
    }
}
```

`SetPolyline` has a `ReadOnlySpan<float3>` and a `NativeArray<float3>` overload. The last argument is the `SplineSpace` of the input and defaults to `World`. It returns `false` when it changed nothing.

| Field | Meaning |
|---|---|
| `Spacing` | Distance between control points. 0 or less keeps one point per input vertex. |
| `SmoothPasses`, `Smoothing` | Laplacian smoothing: number of passes and strength from 0 to 1. |
| `PinnedEnds` | Points at each end that smoothing leaves alone. At least 1. |
| `Tolerance` | If no vertex moved more than this since the last applied polyline, nothing is rebuilt. Measured in the space of the input. |
| `StartUp` | Up vector for the first normal. |

The point normals are parallel transported along the polyline. The start normal carries over from the previous call, so the tube's twist and UV seam do not jump while the rope moves. `StartUp` seeds the first call, and the first call after the container is re-enabled.

## Settings

| Setting | Why |
|---|---|
| `SplineType.CatmullRom` | The curve passes through the fitted points. |
| `SampleMode.Uniform` | Samples, and so tube rings, are evenly spaced in length. |
| Larger `Spacing` | Fewer points: a cheaper rebuild and a rounder rope. |
| `SmoothPasses` 1 to 2 | Removes simulation jitter. More passes round the rope off. |
| `Tolerance` above 0 | A resting rope costs almost nothing. |
| Lower `SampleRate` on the container | Fewer tube rings. On a phone this is the largest saving. |
| `NormalMethod.SplineNormals` on the tube | Uses the stable normals. |

## Measurements

Measured in the Unity editor on a Mac, in batch mode. 20 ropes of 40 vertices, `Spacing` 0.25 (46 points each), 2 smoothing passes. These times do not include the tube mesh; the phone numbers below do.

| Per frame, all 20 ropes | Time |
|---|---|
| `SetPolyline` fit only | about 23 µs |
| `SetPolyline` plus spline rebuild | 123 to 131 µs |
| `SetPoints` plus rebuild | 105 to 119 µs |
| All 20 skipped by `Tolerance` | about 4 µs |

The fit costs about 1.1 µs per rope. `SetPolyline` is not faster than `SetPoints` with your own points. It saves you the resampling and the normals.

Input with bunched vertices (spacing ratio 1:8), Catmull-Rom:

| Input | Largest to smallest baked-sample gap | Deviation from the polyline |
|---|---|---|
| Raw points, `Parametric` | 12.5 | 0.0366 |
| Raw points, `Uniform` | 1.00 | 0.0366 |
| `SetPolyline`, `Parametric` | 1.03 | 0.0285 |
| `SetPolyline`, 2 passes at 0.5 | 1.03 | 0.0664 |

`SampleMode.Uniform` alone evens the tube's ring spacing. `SetPolyline` also evens the control points, supplies stable normals and follows the polyline more closely. The largest change of a normal between two frames was 4.5 degrees with the carried seed. Re-seeding from a fixed up vector every frame gave flips of 90 degrees.

### On a phone

Release IL2CPP players. 20 ropes of 40 vertices, each with one `SplineTube` of 8 sides, all moving every frame. The time is the main thread's cost per frame for the set calls, the spline rebuilds and the tube meshes, as a median over 300 frames. No frame allocated.

Huawei P smart 2019 (Kirin 710):

| `SampleRate` | Rings per rope | `Multithreaded` off | `Multithreaded` on |
|---|---|---|---|
| 10 (default) | 432 | 10.3 to 12.9 ms | 10.7 ms |
| 4 | 173 | 7.8 ms | not measured |
| 2 | 87 | 6.1 ms | not measured |

The default row ran twice; the other rows ran once. For comparison, code equivalent to 0.1.0 took 21.2 ms at `SampleRate` 10, 10.9 ms at 4 and 8.5 ms at 2 with `Multithreaded` off, and 13.5 ms at 10 with it on.

On an iPhone 16 Pro the 20 ropes cost 2.0 ms at `SampleRate` 10 and 1.4 ms at 2.

- The tube mesh and the spline rebuild are the cost. The `SetPolyline` fit is 0.22 ms of each Huawei row and 0.04 ms on the iPhone.
- With the defaults the Huawei now fits in 16.7 ms with little to spare. Lower `SampleRate` for room. At 4 a facet is a little shorter than the tube's radius; at 2 the rope looks segmented in bends.
- `Multithreaded` on the tube gains little at any size now.
- About 5 to 6 ms stays however small the tubes get. A rope that rests under `Tolerance` avoids it: 20 resting ropes cost 0.2 ms together.
- A tube with a gap costs the same as two clipped tubes.

## Queries after a set

A container query rebuilds a dirty spline first. `Evaluate`, `Length`, `GetPercent`, `EvaluateAtDistance` and the others see the new curve right after `SetPoints` or `SetPolyline`, in the same frame.

```csharp
Spline.SetPolyline(Vertices, _fit);
float3 tip = Spline.EvaluatePositionAtDistance(Spline.Length);
```

`RebuildImmediate()` forces the rebuild when you need the baked samples at once. `EvaluateAtDistance(double distance, out CurveSample sample)` and `EvaluatePositionAtDistance(double distance)` take a distance in world units.

## Clip units

`ClipRange` is in spline percent. What a percent means follows the container's `SampleMode`: with `Parametric` it is even per segment, with `Uniform` it is arc length. For a clip in length, set `Uniform`, or convert with `GetPercent(distance)`.

## Objects on a clipped end

A consumer's own queries work in its clipped range. On a clipped tube, `tube.EvaluatePosition(0.0)` and `tube.EvaluatePosition(1.0)` are the visible ends. Use them to keep a pin, a cap or another object on the end.

```csharp
Tube.SetClipRange(0.0, 0.6);
Pin.position = Tube.EvaluatePosition(1.0);
Pin.rotation = Tube.Evaluate(1.0).Rotation;
```

`SplineObjects` places items from the start of the clip. Its `SpiralRule` winds items around the path, and `SplinePlacement.Seed` fixes the random choices. It has no spacing anchored at the middle.

## Cutting a rope

`SplineTube` can leave a gap in the middle. It stays one mesh and one renderer, drawn in two pieces, each capped with the tube's `CapMode` at the gap edges. See [Mesh generators](mesh-generators.md#splinetube).

```csharp
Tube.SetGap(0.45, 0.55);
```

The values are percent of the tube's clipped range. A gap is empty when `from` is not below `to`, which is the default. UVs stay as if there were no gap.

## Sliding window

`SplineOps.SlicePolyline` copies the part of a polyline between two distances. Move the window along a track to make a snake or a vacuum hose that sucks into a target, and pass the result to `SetPolyline`.

```csharp
var window = new NativeList<float3>(Allocator.Persistent);

void LateUpdate()
{
    _head += Speed * Time.deltaTime;
    SplineOps.SlicePolyline(Track, _head - Length, _head, window);
    Spline.SetPolyline(window.AsArray(), _fit);
}
```

`SlicePolyline` clears the output list first. `from` and `to` are distances along the polyline, clamped to its length. Dispose the list in `OnDestroy`.

## Limits

- A closed container is fitted as an open polyline.
- Resampling stops at 65,536 points.
- `Tolerance` is measured in the space of the input.
- Smoothing trades fidelity for roundness.
- A tube gap on a closed spline opens the loop at the gap. With `NormalMethod.Recalculate` the normals are not averaged across the seam while a gap is set.
