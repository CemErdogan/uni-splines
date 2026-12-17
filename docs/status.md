---
title: Status
nav_order: 16
permalink: /status/
---

# Status

What is tested, what is not, and the known limits of version 0.2.0.

## Tested environment

| Item | Version |
|---|---|
| Unity | 6000.3.28f1 |
| Render pipeline | URP 17.3 |
| Burst, Collections, Mathematics | 1.8.31, 2.7.1, 1.3.3 |
| Machine | Apple M4 Max, 13 job workers |
| Scripting backend | Mono, in the editor |
| Entities (optional) | 1.5.0 |

`package.json` declares Unity 6000.0 and needs Burst 1.8.17, Collections 2.5.1 and Mathematics 1.3.2 or newer. Those minimum versions and Unity versions before 6000.3 were not tested.

## Verified

- Edit-mode, play-mode, performance, Entities and TextMeshPro test assemblies. Results are checked against reference implementations (quadrature for lengths, brute force for nearest points, RK4 for frames, analytic bends, finite differences for normals). Accuracy numbers are on the [performance page](performance.md#accuracy).
- 1 896 edit-mode tests pass (27 GUI tests that need a window are skipped in batch mode), 1 219 play-mode tests pass with 2 skipped, and 36 Entities tests pass. The 37 windowed GUI tests were last run for 0.1.0.
- Every zero-allocation count was 0. A test fails only when every repeated attempt allocates, so an allocation that happens now and then could pass.
- In a project with only this package and the test framework (no URP, no TextMeshPro), the package compiles, 1 894 edit-mode and 1 218 play-mode tests pass, and the line shader's built-in pipeline pass compiles.
- 35 TextMeshPro tests pass.
- Benchmarks were repeated. The numbers on the [performance page](performance.md) held within 15%.
- The knot scene ran in macOS players (Mono and IL2CPP) and on an iPhone 16 Pro (IL2CPP). See [player builds](performance.md#player-builds).
- A rope benchmark (20 ropes of 40 points, one 8-sided `SplineTube` each, all moving every frame) ran in a release IL2CPP Android player on a Huawei P smart 2019 (Kirin 710), see [Simulation-driven splines](simulation-driven-splines.md#on-a-phone).
- Every sample imports through the Package Manager. In the full project the scenes play, reopen and reload without errors. In the minimal project (no URP) they load with pink materials.

## Editor GUI

The editor tools were checked in three ways. The first two are 37 windowed tests (named `EditorGui*Tests`):

- Drawn: the GUI ran without errors in every listed state. What the tool does when used is not checked.
- Driven: synthetic events were sent and the result was checked, for example select, box select, a drag with undo, create on a plane, merge, split and the modifier handles.
- By hand: tested by hand.

## Not verified

- The GameObject menu placing new splines and nodes into the open prefab in Prefab Mode has no test.
- `SplineText` with a real font in the tests. It rendered correctly with LiberationSans SDF in a capture scene, checked by eye only. The glyph layout maths is tested, and the TextMeshPro tests run. The text straightening when its spline goes away has no test.
- Player builds other than the knot and rope benchmarks. The tests, the samples and the editor tools did not run in a player. The only Android testing is the rope benchmark on one Huawei P smart 2019. No Windows or console build was made.
- Line rendering in URP Deferred and with SSAO has not been looked at in a rendered frame. The opaque line shader is checked by its pass tags and by compiling.
- Line rendering without URP. In a project without URP, the test of the opaque line shader's URP passes is skipped.
- Unity versions other than 6000.3.28f1, and Entities versions other than 1.5.0.
- Dreamteck Splines in play mode, except the knot scene and single rebuilds. The other Dreamteck benchmarks ran in edit mode.
- The samples in `Samples~/Basics` have no standing tests. They were tested once.

## Known limits

### Core

- Centripetal and chordal Catmull-Rom splines are continuous in direction but not in speed at joints when the parameter is uniform in point index. Constant-speed movement goes through arc length.
- Insert and split keep the shape exactly only for Bézier and linear splines. On Catmull-Rom and B-spline the shape changes by 2e-3 and 6e-3 of the extent on smooth test curves.
- Breaking a closed Catmull-Rom or B-spline changes the two end segments.
- Distribute evenly is accurate when the segments turn gently.
- Minimal-twist frames lose accuracy near cusps (0.03 to 0.08 rad) and still jump at tangent corners.
- Cached projection is slower and less accurate than exact projection. Exact is the default. Trackers should use the warm-started projection (`ProjectNear`).
- Moving or rotating a spline's transform is cheap. Changing its scale is a full rebuild. Lengths are world lengths.
- `ConvertToBezier` can drift slightly on a non-uniformly scaled local spline with alpha above 0.

### Components

- A step longer than the clip fires each trigger at most once.
- `SplineContainer.CheckTriggers(start, end)` does not cross the seam of a closed spline. Use the overload with `wrapped`. Tracers handle the seam themselves.
- A mover keeps its relative place on the clip when its spline changes length, so its arc distance changes. After a spline swap or a clip change it keeps its distance and clamps it.
- Follow offsets run along the spline axis whatever the travel direction.
- An anchor with `FollowTarget` does not follow its target through `SwitchSpline`. It stays on its own spline and jumps to the target's new distance there.
- At the end of an open spline a mover with `FollowWrap.Default` stops before `OnNode` runs, so a `SwitchSpline` there loses the rest of that step.
- Undo does not restore node bindings after point indices shift. Mirror, primitive and preset Apply replace all points and drop bindings past the new count. Undo in play mode does not restore the native spline.
- Mesh corners: detection can misfire on coarse tight bends, very sharp corners are not watertight, and a tube radius near the radius of curvature can give bad triangles.
- Surface fill is quadratic in the worst case, and self-intersecting outlines get a best-effort fill.
- Extruded source meshes need enough segments along Z. Loft rails that run in opposite directions twist the surface. Source meshes must be readable.
- The line shader has no shadow caster pass.
- Particles: positions inside the path are linear between the consumer's samples, the controller needs a free custom data stream, and size and colour apply at birth only.
- Placement rules that you write yourself run per object on the main thread.
- `Run` is called outside play mode only for consumers that override `RunsInEditMode` to return true. The mesh generators do.
- Blend adds each weighted channel to channel 0 as a difference. Spherical interpolation uses the centroid of the base points.
- Bender accuracy follows the sample rate. Bend and Enter edit mode are not undoable.
- The time of a 2D collider update is almost all inside Unity's collider rebuild.
- SVG import does not support `use` and `symbol`, clip paths, masks, patterns, markers, nested viewports, CSS transforms, units or text. CSV has no column for spline type or for closed.
- Entities: entities with a `SplineFollow` must be root entities, a moving baked spline uses the previous frame's transform, and only simple movers bake. A replaced `BakedSpline.Blob` is detected by reference, so writing new contents into the same blob is not picked up.
- Nodes: on a local-space container with a node whose update mode is `None`, if the container turns while the node stays still, the next node move turns the point back. Changing `Space` on a disabled container leaves the stored frame stale until it is enabled.
- Thickness drawing in the editor is a session toggle and is not saved.
