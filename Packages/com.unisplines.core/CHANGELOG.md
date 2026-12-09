# Changelog

All notable changes to this package are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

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
