---
title: Bender, colliders, text
nav_order: 8
---

# Bender, colliders, text

Timings are on the [performance page](performance.md).

| Component | Does |
|---|---|
| [`SplineBender`](#splinebender) | Bends objects, meshes and child splines along the spline. |
| [`SplinePolygonCollider2D`](#splinepolygoncollider2d) | Writes a `PolygonCollider2D` from the spline. |
| [`SplineEdgeCollider2D`](#splineedgecollider2d) | Writes an `EdgeCollider2D` from the spline. |
| [`SplineBoxColliders`](#splineboxcolliders-and-splinecapsulecolliders) | Lays box colliders along the spline. |
| [`SplineCapsuleColliders`](#splineboxcolliders-and-splinecapsulecolliders) | Lays capsule colliders along the spline. |
| [`SplineText`](#splinetext) | Bends TextMeshPro text along the spline. |

## Components

### SplineBender

![SplineBender](assets/bender.gif)

Use it when you have objects built in a straight line, like a modular road or a fence, and want them to follow a curve.

It bends a hierarchy of objects along a spline. For each object it can bend the transform, the mesh, mesh colliders and child splines. The maths is on the [mathematics page](mathematics.md).

```csharp
var bender = root.AddComponent<SplineBender>();
bender.Spline = spline;
bender.Axis = BendAxis.Z;
bender.Bend();
```

| Member | Type | Default | Meaning |
|---|---|---|---|
| `Axis` | `BendAxis` | `Z` | The axis of the hierarchy that is laid along the spline. |
| `Uniform` | `bool` | true | Measure position along the spline by distance. When false, by percent. |
| `Multithreaded` | `bool` | false | Run the vertex job in parallel. Meshes with many vertices use it anyway. |
| `ColliderUpdateInterval` | `float` | 0 | Minimum seconds between collider updates. |
| `Bend()` | method | | Captures the rest pose of every object, then bends. In the inspector the button reads "Bend", and "Bending: click to enter edit mode" while bent. |
| `EnterEditMode()` | method | | Restores the rest pose so you can edit the hierarchy. |
| `RefreshObjects()` | method | | Picks up new children. |
| `GetProperty(index)`, `SetProperty(index, property)` | method | | Per-object toggles. |
| `ObjectCount`, `IsBending`, `RestBounds`, `AxisLength` | read-only | | State of the bend. |

`BendProperty` has `Target`, `Enabled`, `ApplyRotation`, `ApplyScale`, `BendMesh`, `BendCollider` and `BendSpline`, all true by default for a captured object.

Limits: the bend is only as accurate as the sample rate. `Bend()` and `EnterEditMode()` are not undoable.

### SplinePolygonCollider2D

![SplinePolygonCollider2D](assets/polygon-collider.gif)

Use it in 2D for solid ground or a filled shape, like a hill or a platform with a thickness.

It needs a `PolygonCollider2D` on the same object and writes its points.

```csharp
var polygon = go.AddComponent<SplinePolygonCollider2D>();
polygon.Spline = spline;
polygon.Mode = PolygonColliderMode.Path;
polygon.Size = 1f;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Mode` | `PolygonColliderMode` | `Path` | `Path` builds a band of width `Size` around the spline. `Surface` uses the spline's outline as the polygon. |
| `Size` | `float` | 1 | Width of the band in `Path` mode. |
| `Offset` | `float` | 0 | Sideways shift of the band. |
| `UpdateInterval` | `float` | 0 | Minimum seconds between updates. |
| `Collider` | `PolygonCollider2D` | | Read-only. The collider that is written. |

### SplineEdgeCollider2D

![SplineEdgeCollider2D](assets/edge-collider.gif)

Use it in 2D when a thin line is enough, like the surface of a slope or the borders of a level.

It needs an `EdgeCollider2D` on the same object and writes its points.

```csharp
var edge = go.AddComponent<SplineEdgeCollider2D>();
edge.Spline = spline;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Offset` | `float` | 0 | Sideways shift. |
| `UpdateInterval` | `float` | 0 | Minimum seconds between updates. |
| `Collider` | `EdgeCollider2D` | | Read-only. The collider that is written. |

### SplineBoxColliders and SplineCapsuleColliders

![SplineBoxColliders](assets/box-colliders.gif)
![SplineCapsuleColliders](assets/capsule-colliders.gif)

Use boxes in 3D for surfaces with flat sides, like a ramp, a road or a bridge. Use capsules for round shapes, like rails, pipes or ropes.

Each lays one collider along every stretch of samples. The colliders are child objects named "Spline Collider", reused from a pool.

```csharp
var boxes = go.AddComponent<SplineBoxColliders>();
boxes.Spline = spline;
boxes.Width = 1f;
boxes.Height = 0.5f;

var capsules = go.AddComponent<SplineCapsuleColliders>();
capsules.Spline = spline;
capsules.Radius = 0.3f;
capsules.Spacing = 2;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Spacing` | `int` | 1 | Samples covered by one collider. At least 1. |
| `IsTrigger` | `bool` | false | Create trigger colliders. |
| `Material` | `PhysicsMaterial` | none | Physics material. |
| `Layer` | `int` | 0 | Layer of the child objects, 0 to 31. |
| `Width`, `Height` | `float` | 1, 1 | Boxes only. Cross section, multiplied by the point size. |
| `Radius` | `float` | 0.5 | Capsules only. The capsule lies along the stretch. |

`ColliderCount` and `GetCollider(index)` read the active colliders.

### SplineText

![SplineText](assets/text.gif)

Use it for text that follows a curve, like a river name on a map or a title around a logo.

`SplineText` bends TextMeshPro text along a spline. It needs a `TMP_Text` on the same object, and it only exists when TextMeshPro is in the project.

```csharp
var text = tmpObject.AddComponent<SplineText>();
text.Spline = spline;
text.Alignment = SplineTextAlignment.Center;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Scale` | `float` | 1 | Scale of the glyphs. |
| `StartOffset` | `float` | 0 | Distance along the spline from the anchor, in world units. |
| `VerticalOffset` | `float` | 0 | Shift of the baseline along the spline's up vector. |
| `VerticalOffsetUnit` | `SplineTextOffsetUnit` | `World` | `World` uses `VerticalOffset` as a world distance. `Text` scales it with the text, so layers of different sizes, such as a face and a shadow, can share one spline. |
| `Alignment` | `SplineTextAlignment` | `Left` | `Left`, `Center` or `Right`. The text is anchored at the start, the middle or the end of the clip. |
| `KeepVertexEdits` | `bool` | false | Keep per-character vertex changes that an animator makes after a rebuild. See [animators](#vertex-animators). |

Each glyph is placed by its centre at a distance along the spline and rotated to the spline's frame. The TextMeshPro part was only checked by eye. See [Status](status.md#not-verified).

#### Vertex animators

By default `SplineText` ignores vertex changes made by other scripts. Every rebuild bends the text as TextMeshPro laid it out, and disabling the component restores the original straight text.

Turn on `KeepVertexEdits` for text that an animator changes per character, for example scaling characters to zero for a reveal. Then the changes an animator makes after a `SplineText` rebuild are kept through later rebuilds. A text change or `text.ForceMeshUpdate()` drops them. Disabling the component restores the straight text and keeps the edits. The rebuild of 80 glyphs costs 4.3 µs with it off and 4.5 µs with it on (Mac editor).

- The animator must write straight-pose values, cached before the first bend or read after `ForceMeshUpdate()`. Or it must write bent values read after the latest `SplineText` rebuild.
- If it writes from a cache taken at an earlier bend while the spline moves, the glyphs keep an offset until the next text change or `ForceMeshUpdate()`.
- While a tween moves glyphs from a straight-pose cache, the moved glyphs show off the curve until the tween ends.
