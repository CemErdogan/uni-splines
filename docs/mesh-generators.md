---
title: Mesh generators
nav_order: 6
---

# Mesh generators

![Mesh generators](assets/meshes.png)

A mesh generator is a `SplineConsumer` that builds a mesh from the spline's samples. Put each generator on its own child of the spline object (see [component layout](concepts.md#component-layout)). Unity adds a `MeshFilter` and a `MeshRenderer` with it. You assign the material. A generator rebuilds only when the spline, a setting or the transform changed.

| Component | Builds |
|---|---|
| [`SplineExtrude`](#splineextrude) | Copies of source meshes, bent along the spline or placed on it. |
| [`SplineLine`](#splineline) | A ribbon that faces the camera. |
| [`SplinePathMesh`](#splinepathmesh) | A flat ribbon along the spline normals, with an optional height profile. |
| [`SplineTube`](#splinetube) | A tube with optional caps. |
| [`SplineSurface`](#splinesurface) | A filled outline, with optional depth. |
| [`SplineWaveform`](#splinewaveform) | A fill between the spline and a plane. |
| [`SplineLoft`](#splineloft) | A surface between several splines. |

## Generators

### SplineExtrude

![SplineExtrude](assets/generator-extrude.gif)

Use it to repeat a mesh you already have along the spline: fences, rails, planks, a road with your own cross section.

Copies are laid out in channels (`AddChannel()`, `RemoveChannel(index)`, `GetChannel(index)`). Each channel has one or more source meshes (`channel.AddMesh(mesh)`). The mesh's Z axis runs along the spline, and X and Y follow the sample's right and up directions, scaled by the sample size and `Size`.

- `ExtrudeChannel.Type`: `Extrude` bends the mesh along the spline. `Place` puts undeformed copies on it.
- `Count` sets the number of copies, or `AutoCount` fits as many whole copies as the span allows. `Spacing` adds a gap.
- `ClipFrom` and `ClipTo` limit the part of the spline the channel covers.
- `Order`, the `Min`/`Max` offset, rotation and scale ranges, and `UniformScale` randomise the copies. Each range has its own seed.
- `UVMode` is `None` (keep the source UVs), `ClampU`, `ClampV`, `UniformU` or `UniformV`.
- `Handler` is a callback `(percent, ref offset, ref rotation, ref scale)` that changes each copy.
- `ExtrudeMesh` has `Position`, `Rotation`, `Scale`, `Mirror`, `RemoveInnerFaces` and `SubMeshMaterials` for each source mesh.

A source mesh must have Read/Write enabled. After you change a source mesh, call `RefreshSources()`. `UnreadableMeshCount` and `FirstUnreadableMesh` tell you which ones were skipped. The bend is described in [Mathematics](mathematics.md#the-bend-map).

```csharp
var extrude = go.AddComponent<SplineExtrude>();
extrude.Spline = spline;
var channel = extrude.AddChannel();
channel.AddMesh(fenceMesh);
channel.AutoCount = true;
```

### SplineLine

![SplineLine](assets/generator-line.gif)

Use it for thin lines that must be visible from every angle, like an aim guide or a route preview. If the line needs lighting or shadows, use [`SplineTube`](#splinetube).

The vertex shader expands the ribbon toward the camera, so the mesh is not rebuilt per camera. The package has two shaders in a `Resources` folder: `UniSplines/Line` (transparent) and `UniSplines/Line Opaque`. `SplineLine.DefaultMaterial` is made from the first, and the component assigns it when the renderer has no material. The built-in pipeline pass compiles but has not been seen rendering. See [Status](status.md).

`Slices` sets the quads across the width. With `AutoOrient` off the ribbon lies along the sample's right vector.

```csharp
var line = go.AddComponent<SplineLine>();
line.Spline = spline;
line.Size = 0.1f;
```

### SplinePathMesh

![SplinePathMesh](assets/generator-path.gif)

Use it for flat things that follow the spline: roads, trails, rivers, conveyor belts. The height profile can give a road a raised middle.

- `Slices` sets the quads across the width.
- `UseShapeCurve` applies `ShapeCurve` as a height profile from the left edge (0) to the right edge (1). It is baked to 64 values, so call `RefreshShapeCurve()` after you edit the curve in code. `ShapeExposure` multiplies the height.
- `CompensateCorners` mitres the ring at corners so the ribbon keeps its width.

The width is `Size` times the point size.

```csharp
var road = go.AddComponent<SplinePathMesh>();
road.Spline = spline;
road.Size = 4f;
road.Slices = 4;
road.UVMode = UVMode.UniformClamp;
road.CompensateCorners = true;
```

### SplineTube

![SplineTube](assets/tube-live.gif)

Use it for pipes and cables. Lower `Revolve` below 360 for part of the circle, for example an open half pipe.

- `Sides` is the number of segments around the tube, from 3 to 4096 (default 12).
- `CapMode` is `None`, `Flat` or `Round`. A closed spline with the full clip has no ends, so it gets no caps.
- `Revolve` is the angle in degrees the cross section covers. 0 clears the mesh.
- `UVTwist` and `CapUVScale` adjust the UVs.

`Size` is the diameter. Where the radius is larger than the local radius of curvature, it is clamped to 0.9 of it so the tube does not fold into itself.

```csharp
var tube = go.AddComponent<SplineTube>();
tube.Spline = spline;
tube.Sides = 16;
tube.CapMode = TubeCapMode.Round;
tube.Size = 0.5f;
```

A gap cuts the tube without a second object. `GapFrom` and `GapTo` are percent of the clipped range, and `SetGap(from, to)` sets both. The gap is empty when `from` is not below `to`, which is the default. The result is one mesh and one renderer in two pieces, each capped with `CapMode` at the gap edges. UVs stay as if there were no gap. On a closed spline the loop opens at the gap. With `NormalMethod.Recalculate`, normals are not averaged across the seam while a gap is set. Rebuilding costs about the same as two clipped tubes (0.90 ms against 0.92 ms for 10 000 samples with 16 sides, parallel, Mac editor). It saves a mesh, a renderer, a material and a draw call. See [Simulation-driven splines](simulation-driven-splines.md).

```csharp
tube.SetGap(0.45, 0.55);
```

### SplineSurface

![SplineSurface](assets/generator-surface.gif)

Use it when the spline is the border of a shape, like a floor or a pond. Set `Extrude` to get a solid platform.

The outline is projected onto its best-fit plane and triangulated by ear clipping (see [Mathematics](mathematics.md#surface-fill)). It needs at least 3 samples. If the first and last samples coincide, one is dropped.

- `Expand` offsets the outline with mitred corners. The sign sets inward or outward.
- `Extrude` is the depth. It adds a back face and side walls. `ExtrudePath` extrudes along a second spline instead of a straight line.
- `SideUVScale` and `SideUVOffset` set the UVs of the side walls.

```csharp
var surface = go.AddComponent<SplineSurface>();
surface.Spline = closedOutline;
surface.Extrude = 0.5f;
```

### SplineWaveform

![SplineWaveform](assets/generator-waveform.gif)

Use it to fill the space under a curve: graphs, sound waves, the ground in a side-view game.

It fills the area between the spline and a plane through the object's origin, perpendicular to `Axis` (`X`, `Y` or `Z`, default `Y`). `Symmetry` mirrors the wave to the other side of the plane. `Slices` sets the quads between the spline and the plane. `UVWrap` is `Clamp`, `UniformX`, `UniformY` or `Uniform`.

```csharp
var wave = go.AddComponent<SplineWaveform>();
wave.Spline = spline;
wave.Axis = WaveformAxis.Y;
wave.Symmetry = true;
```

### SplineLoft

![SplineLoft](assets/generator-loft.gif)

Use it when two or more curves define the shape, like a sail or a strip of ground between two edges.

The generator's own spline is the first rail. `AddRail`, `SetRail`, `RemoveRail`, `GetRail` and `RailCount` manage the others. Every rail is resampled to the same number of samples, so rows connect sample to sample. `Subdivisions` adds rows between two rails, `Interpolation` is `Linear`, `CatmullRom` (default) or `BSpline`, and `SeparateMaterialIds` gives each strip its own submesh. `RowCount` and `ColumnCount` are read-only.

```csharp
var loft = go.AddComponent<SplineLoft>();
loft.Spline = railA;
loft.AddRail(railB);
loft.Subdivisions = 8;
```

## Base settings

All generators share these.

| Property | Default | Meaning |
|---|---|---|
| `Size` | 1 | Width or diameter. A negative value becomes 0. `SplineLine`, `SplinePathMesh`, `SplineTube` and `SplineExtrude` multiply it by the point size at each sample. `SplineSurface`, `SplineWaveform` and `SplineLoft` ignore it and the point size. |
| `Color` | white | Multiplied with the point colour, after any colour modifier. |
| `Offset` | zero | Shift in the sample's right, up and forward directions. |
| `Rotation` | 0 | Roll in degrees around the forward direction. |
| `DoubleSided`, `FlipFaces` | false | Add a back face, or reverse the winding. |
| `CalculateTangents` | true | Write tangents. When false, the mesh job skips the tangent work. |
| `NormalMethod` | `SplineNormals` | `SplineNormals` uses the frame. `Recalculate` recomputes normals from the triangles, and also smooths the seam where a closed tube or path mesh meets itself. |
| `UVMode`, `UVScale`, `UVOffset`, `UVRotation` | `Clip` | See [UV modes](#uv-modes). |
| `MeshScaleRegion` | empty | Regions that scale the mesh. |
| `IndexFormat` | `Auto` | 16-bit indices up to 65 535 vertices, 32-bit above. `UInt32` forces 32-bit. |
| `Multithreaded` | false | Run the jobs in parallel. It has no effect on `SplineSurface` and `SplineWaveform`. |
| `UpdateCollider` | true | Re-bake a `MeshCollider` on the same object, at most once per `ColliderUpdateInterval` (default 0.1 s). |

`Spline`, `Clip`, `AutoRebuild`, the sample modifiers and `UpdateMethod` come from `SplineConsumer`. `Mesh`, `VertexCount`, `TriangleCount`, `SubMeshCount` and `UsedIndexFormat` are read-only. The inspector hides the options a generator ignores. The vertex is 52 bytes: position, normal, tangent, colour and one UV set.

### UV modes

V runs across the width, 0 to 1. `UVMode` sets U along the spline. `d` is the distance along the generated centre line in world units, counted from the clip start.

| `UVMode` | U at a sample |
|---|---|
| `Clip` | The sample's percent inside the clip, 0 to 1. |
| `UniformClip` | `d`, so the texture density is constant. |
| `Clamp` | The sample's percent of the whole spline. |
| `UniformClamp` | The spline distance at the clip start plus `d`. |

`UVScale`, `UVOffset` and `UVRotation` are applied afterwards. With a very coarse sample rate the uniform modes come out slightly short of the true length.

## Baking

`Bake()` returns a copy of the current mesh as a new `Mesh`. In the editor, every generator inspector has a Bake button, and Window > UniSplines > Bake Meshes bakes many at once. See [Editor](editor.md).

## Limits

- A turn of more than 20 degrees at a sample counts as a corner. The ring is duplicated with a clamped mitre. Coarse, tight bends can be misdetected, and very sharp corners are not watertight.
- A tube radius close to the radius of curvature can give bad triangles.
- A surface outline of several thousand samples with many reflex vertices takes milliseconds to fill. A self-intersecting outline gets a best-effort fill.
- Extruded source meshes need enough segments along Z to follow a bend.
- Loft rails that run in opposite directions twist the surface.
- The line shader has no shadow caster pass.
- Colours go into the vertex colours. The URP Lit shader does not read them, so point colours, `Color` and colour modifiers only show with a shader that does. The package has no lit shader that does.
- Vertex colours are written as given, with no colour-space conversion. In a linear-space project, pass `color.linear` if the result looks washed out.
