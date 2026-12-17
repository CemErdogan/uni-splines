# Changelog

All notable changes to this package are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [0.2.0] - 2026-12-17

Faster rebuilds and meshes for low-end phones, plus a few additions. Upgrading from 0.1.0 needs no code or scene changes. Turn on `SplineText.KeepVertexEdits` if you animate text per character.

### Added

- `SplineContainer.SetPolyline` and `PolylineFit`: resamples a raw polyline, smooths it and writes stable point normals in one Burst call. It skips the rebuild when no vertex moved more than `Tolerance`.
- `SplineOps.SlicePolyline` for sliding a fixed-length window along a track.
- `SplineContainer.EvaluateAtDistance` and `EvaluatePositionAtDistance`.
- `SplineTube.GapFrom`, `GapTo` and `SetGap`: cut a tube into two capped pieces in one mesh.
- `SplineText.VerticalOffsetUnit` (`World` or `Text`), so text layers of different sizes can share one spline.
- `SplineText.KeepVertexEdits` (default off): keeps per-character vertex changes that an animator makes after a rebuild, such as characters scaled to zero for a reveal. A text change or `ForceMeshUpdate()` drops them. Off, the component works as in 0.1.0.
- `SegmentArc.NoCells`: the `SolveCells` value of a segment whose inverse arc-length cells are not built yet.
- Documentation: new page on simulation-driven splines.

### Changed

- The `SplineTube` mesh job does the per-ring work once, uses one tangent per ring when UVs are not rotated, and skips tangent work when `CalculateTangents` is off. 20 tubes of 8 sides and 391 rings, single-threaded, Mac editor: 1.73 ms to 0.58 ms.
- `SplinePathMesh`, `SplineWaveform` and `SplineSurface` got the same treatment: the generate step is 37 to 63% faster, and 60 to 79% faster with tangents off. `SplineLoft` is 7 to 11% faster, and 28% with tangents off. `SplineExtrude` is unchanged.
- Spline rebuild: Catmull-Rom knot intervals are computed once per point pair without `pow`. A full rebuild is 13% faster per Catmull-Rom segment and 15% faster per linear segment.
- Arc length of smooth segments comes from a float Gauss rule, with the old double-precision path as the fallback. The length error stays under 1e-6 relative (measured maximum 7.7e-8).
- A container whose only subscribers are mesh generators that read no distances skips the inverse arc-length cells. They are filled in the first time something asks for a distance, without rebuilding meshes. A tube-only container at `SampleRate` 10 rebuilds about 2.6 times faster.
- On a Huawei P smart 2019, 20 ropes with one 8-sided tube each driven by `SetPoints` cost 19.4 ms per frame at `SampleRate` 10 before and 9.7 to 11.3 ms now (two runs). At 4 it is 10.8 and 6.7 ms, at 2 it is 7.9 and 5.5 ms. On an iPhone 16 Pro it is 2.45 and 1.84 ms at 10.
- Lengths and sample distances can differ from 0.1.0 by up to 1e-6 relative. Catmull-Rom shapes can differ in the last float bit.
- Costs that went up: a single `GetDistance` call is 6 to 10% slower (1.4 to 2.4 ns), `GetPercents` batches are 6.5% slower, and re-baking samples after only `SampleRate` changed is 7% slower. `SegmentArc` is 40 bytes larger (144 to 184 bytes per segment).

## [0.1.0] - 2026-12-08

First public release.

### Added

- Spline core: `ControlPoint`, Bézier, Catmull-Rom, B-spline and linear splines, closed and 2D splines, `NativeSpline` on unmanaged memory, exact evaluation, batch queries, arc-length travel, nearest-point projection, three sample modes (parametric, uniform, adaptive), interpolated and minimal-twist frames, and `SampleBuffer`.
- Point operations and primitives: reverse, break, weld, merge, insert, split, mirror, flatten, distribute evenly, catenary and eight primitive shapes.
- `SplineContainer` with deferred rebuilds, `SplineConsumer` with clip ranges, sample modifiers (offset, rotation, colour, size), `SplineMarker` and `MarkerGroup` triggers, and `SplineNode` junctions.
- Tracers: `SplineMover`, `SplineSnapper`, `SplineAnchor`, speed modifiers, junction switching and a batched job for movers.
- Mesh generators: `SplineLine`, `SplinePathMesh`, `SplineTube`, `SplineSurface`, `SplineExtrude`, `SplineWaveform` and `SplineLoft`.
- Controllers: `SplineParticles`, `SplineObjects`, `SplineInstances`, placement rules, `SplineLength`, `SplineBlend` and `SplineBender`.
- Colliders for 2D and 3D, and `SplineText` for TextMeshPro.
- Scene editor with inspectors, tools, presets, a tools window (terrain levelling, SVG and CSV import and export, catenary, spawn, update, explorer) and mesh baking.
- Optional Entities assembly with `BakedSpline`, `SplineRef` and `SplineFollow`.
- Seven samples: Showcase, Basics, Snake, Beads, Ropes, Train and Tentacles. All scenes play by themselves. Scenes need URP.
- Edit-mode, play-mode, performance, Entities and TextMeshPro tests.
