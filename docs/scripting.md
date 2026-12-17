---
title: Scripting
nav_order: 11
---

# Scripting

All types are in the `UniSplines` namespace. Editor code is in `UniSplines.Editor`. Timings are on the [performance page](performance.md).

## Editing a spline at runtime

```csharp
var spline = gameObject.AddComponent<SplineContainer>();
spline.Type = SplineType.Bezier;

var a = new ControlPoint(new float3(0f, 0f, 0f));
a.TangentOut = new float3(2f, 0f, 0f);
a.TangentIn = -a.TangentOut;
spline.SetPoints(new[] { a, new ControlPoint(new float3(10f, 0f, 0f)) });

spline.AddPoint(new ControlPoint(new float3(10f, 0f, 8f)));
spline.SetPointPosition(1, new float3(10f, 2f, 0f));
spline.Closed = false;
```

- Edits are deferred. Many edits in one frame cost one rebuild, and any query sees them at once. See [Concepts](concepts.md).
- `SetPoints` takes a span, an array or a `NativeArray` and copies the data into native memory. In play mode the serialized array is updated only when the component is disabled or serialized.
- The `space` argument defaults to `SplineSpace.World`.
- `SetPoint` and the per-field setters rebuild only the affected segments.

## Following a polyline

`SetPolyline` fits a raw polyline from a simulation to the spline in one Burst call, with smoothing and stable normals. It returns `false` and rebuilds nothing when no vertex moved more than `Tolerance`.

```csharp
var fit = new PolylineFit { Spacing = 0.25f, SmoothPasses = 2, Smoothing = 0.5f, PinnedEnds = 1, Tolerance = 0.001f, StartUp = new float3(0f, 1f, 0f) };
spline.SetPolyline(vertices, fit);
```

`EvaluateAtDistance(distance, out sample)` and `EvaluatePositionAtDistance(distance)` query by world distance. Container queries rebuild a dirty spline first, and `RebuildImmediate()` forces it. See [Simulation-driven splines](simulation-driven-splines.md).

## Move along a spline

```csharp
double percent = spline.GetPercent(12f);      // distance to percent
double ahead = spline.Travel(percent, 3f);    // 3 units on
CurveSample at = spline.Evaluate(ahead);
```

Pass `Direction.Backward` to `Travel` to go the other way. The overload with `out float moved` returns how far it went, which is less than asked at the end of an open spline.

## Batch calls

For per-element work, use the batch calls. They take `Span`, `ReadOnlySpan` or `NativeArray`.

```csharp
Span<double> percents = stackalloc double[64];
Span<CurveSample> samples = stackalloc CurveSample[64];
for (var i = 0; i < 64; i++) percents[i] = i / 63.0;
spline.Evaluate(percents, samples);

spline.EvaluateUniform(0.0, 1.0, samples);   // 64 samples at equal distances
```

`EvaluatePositions`, `EvaluateAtDistance`, `EvaluatePositionsAtDistance` and `Project(positions, results)` work the same way.

## NativeSpline

`NativeSpline` is the unmanaged spline behind every container. You can create your own and query it from Burst jobs.

```csharp
var native = new NativeSpline(Allocator.Persistent);
native.Type = SplineType.CatmullRom;
native.SetPoints(points);          // ReadOnlySpan<ControlPoint>
native.Rebuild();                  // required after changes
CurveSample s = native.Evaluate(0.5);
float length = native.Length;
native.Dispose();
```

- Call `Rebuild()` after you change points or settings and before you query. It returns true when something changed.
- `SetTransform(localToWorld)` sets the object-to-world matrix. Queries return world-space results.
- `container.Native` returns the container's own spline after flushing any pending rebuild. Do not dispose it.
- Queries only read. Run them from jobs while nobody calls `Rebuild()` or a setter on the same spline.
- It has the container's query members (`Evaluate`, `EvaluateUniform`, `GetPercent`, `Travel`, `Project`, `ProjectNear`, `ProjectCached` and so on), plus `InsertPoint` and `RemovePoint`. `Segments`, `Arcs` and `BakedSamples` expose the internal tables read-only.

## Writing a custom SplineConsumer

Subclass `SplineConsumer` and override the hooks. Do not add an `Update` method.

```csharp
public sealed class SampleCounter : SplineConsumer
{
    [SerializeField] float _size = 1f;

    public float Size
    {
        get => _size;
        set { _size = value; Rebuild(); }
    }

    protected override bool RunsEveryTick => true;

    protected override void Build()
    {
        var samples = Samples;   // this consumer's samples, clipped, with modifiers applied
    }

    protected override void PostBuild()
    {
        // apply results on the main thread
    }

    protected override void Run()
    {
        // per-frame work, in the phase set by UpdateMethod
    }
}
```

| Hook | When it runs |
|---|---|
| `Build()` | The spline, the clip or a modifier changed, or `Rebuild()` was called. Compute here. |
| `PostBuild()` | Right after `Build()`. Apply results here. |
| `Run()` | Every tick, in the phase of `UpdateMethod`, if `RunsEveryTick` is true. |
| `ModifySamples(samples)` | After the samples are built, before `Build()`. Change them in place. |
| `UsesSamples` | Return false if you never read `Samples`. It saves building them. |
| `RunsInEditMode` | Return true to also run `Run()` in edit mode. Default false. |

Call `Rebuild()` from your setters, or `RebuildImmediate()` to build right now. `Awake`, `OnEnable`, `OnDisable` and `OnValidate` are `protected virtual`. Call the base version if you override them.

## Point operations

`SplineOps` is a static class of operations on `ControlPoint` buffers. They take spans and either change them in place or write into a `NativeList<ControlPoint>` that you provide, so they allocate nothing themselves.

| Group | Methods |
|---|---|
| Structure | `Reverse`, `Break`, `WeldClosingPoint`, `Merge`, `Insert`, `Split`, `CatmullRomToBezier`, `SetCatmullRomTangents` |
| Selection | `Center`, `MoveCenterTo`, `Flatten`, `Mirror`, `MirrorAcrossPlane`, `DistributeEvenly` |
| Normals | `FlipNormals`, `SetNormals`, `LookAtNormals`, `AlignNormals`, `MakeNormalsPerpendicular`, `RotateNormals`, `CalculateNormals` |
| Cables | `CatenaryBySag`, `CatenaryBySlack` |

The enums are `SplineOps.Endpoint` (`Start`, `End`), `SplineOps.Axis` (`X`, `Y`, `Z`) and `SplineOps.FlattenTarget` (`Positions`, `Tangents`, `Both`). Insert and split keep the shape exactly only for Bézier and linear splines. Distribute evenly is accurate when the segments turn gently.

`SplinePrimitives` fills a `NativeList<ControlPoint>` with a shape and returns its `Shape` (type and closed flag): `Line`, `Ellipse`, `Rectangle`, `RoundedRectangle`, `Capsule`, `Polygon`, `Star` and `Spiral`. `Orient` rotates the result.

```csharp
var points = new NativeList<ControlPoint>(Allocator.Temp);
var shape = SplinePrimitives.Star(2f, 0.5f, 5, points);
spline.Type = shape.Type;
spline.Closed = shape.Closed;
spline.SetPoints(points.AsArray());
points.Dispose();
```

## Sample buffers

`SampleBuffer` copies a container's samples, with its own clip range. You can query it after the spline changes.

```csharp
using var buffer = new SampleBuffer();
spline.GetSamples(buffer);
buffer.Clip = new ClipRange(0.2, 0.8);
CurveSample s = buffer.Evaluate(0.5);
```

It has `Evaluate`, `EvaluatePosition`, the range fills `Evaluate(results, from, to)` and `EvaluatePositions(positions, from, to)`, `CalculateLength`, `Travel`, `Project`, `GetSample`, `Count`, `Loops` and `Dispose`. `GetClippedSampleCount(out startIndex, out endIndex)` returns how many samples fall inside the clip. `GetSamplingValues(percent, out sampleIndex, out lerp)` returns the sample index and blend weight for a clip percent.
