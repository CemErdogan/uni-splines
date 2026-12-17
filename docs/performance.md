---
title: Performance
nav_order: 13
---

# Performance

Tables are from version 0.1.0 unless a section says otherwise. Version 0.2.0 made spline rebuilds and tube meshes faster, see the package changelog.

Measured on an Apple M4 Max with Unity 6000.3.28f1 and Burst 1.8.31, against Dreamteck Splines 3.0.6. Each number is the median of repeated measurements.

The knot scene ran in player builds on the Mac and on an iPhone 16 Pro. A rope benchmark ran in release IL2CPP players on a Huawei P smart 2019 and the iPhone, see [Simulation-driven splines](simulation-driven-splines.md#on-a-phone). Every other table is from the editor, which runs C# on Mono. Dreamteck is plain C# and was 3 to 4 times faster in the IL2CPP player than in the editor, so the editor tables are not player numbers.

## The knot scene

![Knot scene](assets/hero.gif)

A closed spline changes every frame: its point count goes from 1 001 down to 501 and back, and the points move in a wave. The spline and a 10-sided tube are rebuilt every frame, and 10 080 objects move along it. Both libraries build the same scene. Dreamteck runs with multithreading off and on. With it on, the spline sampling and part of the tube build go to a thread, and the 10 080 movers stay on the main thread.

The time is the spline work per frame, from the start of Update to the end of PreLateUpdate. It includes the mesh upload and the jobs, and leaves out rendering.

### Editor

![Knot scene speed](assets/knot-speed.svg)

![Knot scene allocations](assets/knot-allocations.svg)

| | UniSplines | Dreamteck | Dreamteck, multithreaded |
|---|---|---|---|
| Time per frame, median (min to max) | 1.08 ms (0.78 to 1.37) | 22.2 ms (19.6 to 25.1) | 18.8 ms (17.3 to 35.1) |
| Second run, median | 1.09 ms | 22.6 ms | 18.9 ms |
| GC allocations per frame | 0 | 10.9 (about 2.0 MB) | 5.0 on the main thread (about 2.0 MB on all threads) |

With multithreading on, the other Dreamteck allocations happen on its threads, where the counter does not see them. The tube mesh is one frame behind the points.

### Player builds

![Knot scene speed in player builds](assets/knot-player-speed.svg)

Release builds, vSync off. The Mac player has no frame cap. The iPhone ran at 60 fps (16.7 ms per frame). The iPhone rows give two runs.

| Build | UniSplines | Dreamteck | Dreamteck, multithreaded |
|---|---|---|---|
| Mac, Mono | 1.08 ms | 19.7 ms | 16.3 ms |
| Mac, IL2CPP | 1.05 ms | 6.27 ms | 6.22 ms, spline only |
| iPhone 16 Pro, IL2CPP, nothing else in the frame | 6.62 and 6.12 ms | 7.01 and 6.99 ms | 7.05 and 6.95 ms, spline only |
| iPhone 16 Pro, IL2CPP, busy main thread (6 ms) | 1.34 and 1.33 ms | 6.89 and 6.90 ms | 6.89 and 6.85 ms, spline only |

"Spline only" means only the spline is on a thread and the tube is built on the main thread. "Busy main thread" means the main thread runs an empty loop for 6 ms of each 16.7 ms frame, outside the measured time, like a game that does other work.

- The Mono player matches the editor. In the Mac IL2CPP player UniSplines is about 6 times faster than Dreamteck.
- Full Dreamteck multithreading (spline and tube) gave invalid results under IL2CPP: 5.5 to 5.6 ms on the Mac and 6.0 to 6.2 ms on the iPhone, but the tube mesh updated in only 1 to 10 of 75 frames and each run logged 91 to 101 exceptions. In one other iPhone setup it updated in 75 of 75 frames with no errors, at 6.1 to 6.2 ms. The cause is not confirmed. In the Mono player it worked.

GC allocations per frame, counted in a development build of the same player. The multithreaded column has only the spline on a thread.

| Build | UniSplines | Dreamteck | Dreamteck, multithreaded |
|---|---|---|---|
| Mac, Mono | 0 | 10.9 (about 2.0 MB) | 9.9 (about 2.0 MB) |
| Mac, IL2CPP | 0 | 10.9 (about 2.0 MB) | 9.9 (about 2.0 MB) |
| iPhone 16 Pro, IL2CPP | 0 | 10.9 (about 2.0 MB) | 9.9 (about 2.0 MB) |

### On the iPhone

With nothing else in the frame, iOS ran the UniSplines main-thread work on an efficiency core at 60% to 73% of its top clock, and Dreamteck on a performance core at 96% to 100%. The main thread used 6.54 ms of CPU time in the 6.62 ms, so it was not waiting for jobs. With 0 job workers it took 8.5 ms.

With a busy main thread both ran on a performance core. UniSplines started each frame at 76% to 83% of the top clock and Dreamteck at 99%. The UniSplines time then splits almost like on the Mac: spline rebuild 0.32 ms (Mac 0.33), tube 0.51 ms (0.46), movers and the rest 0.51 ms (0.27). A real game keeps the main thread busy, so the busy row is the one to expect.

At 120 fps (`CADisableMinimumFrameDurationOnPhone` set in Info.plist) the idle case took 2.7 ms in both runs, on a performance core at about half clock. The Mac shows a weaker form of the same effect: 1.72 ms when capped at 120 fps, and 1.06 ms with the cap and a busy main thread.

Limits: one phone, iOS 27.2. Thermal state was nominal and Low Power Mode was off in every run. The core type and clock speed come from a timing probe in the app, not from the OS.

### Memory

Memory that the scene adds to an empty player, in MB. Each library ran in its own player process, for 3 000 more frames after the 75 measured ones. Release builds, two runs. One number means both runs gave the same. "Objects only" is the 10 082 empty GameObjects that both scenes have, with no spline library. In the multithreaded column the Mono build has full multithreading and the IL2CPP builds have only the spline on a thread.

Process memory, highest value. This is the footprint the OS counts for the app, and the number iOS limits.

| Build | Objects only | UniSplines | Dreamteck | Dreamteck, multithreaded |
|---|---|---|---|---|
| Mac, Mono | 9.9 and 10.2 | 48.2 and 46.9 | 67.2 and 66.6 | 66.8 and 67.1 |
| Mac, IL2CPP | 9.1 and 9.2 | 46.3 and 45.8 | 72.2 and 67.3 | 70.6 and 72.1 |
| iPhone 16 Pro, IL2CPP | 13.1 and 13.3 | 43.5 and 43.7 | 70.5 and 71.0 | 69.2 and 72.8 |

The parts that Unity reports:

| Build | Part | Objects only | UniSplines | Dreamteck | Dreamteck, multithreaded |
|---|---|---|---|---|---|
| Mac, Mono | Managed, in use after a GC | 0.5 | 8.9 | 20.1 | 20.2 and 20.1 |
| | Managed, highest | 0.5 | 9.2 | 41.8 and 43.3 | 42.7 and 41.8 |
| | Managed heap size | 1.0 | 11.5 | 47.4 and 47.5 | 47.5 and 47.4 |
| | Native, in use | 7.8 and 8.1 | 23.0 and 22.9 | 12.0 and 11.7 | 11.8 and 11.7 |
| Mac, IL2CPP | Managed, in use after a GC | 0.5 | 8.9 | 21.4 | 21.5 |
| | Managed, highest | 0.5 | 9.2 | 42.3 and 41.3 | 41.9 and 40.6 |
| | Managed heap size | 0.9 | 10.8 | 49.9 | 49.7 and 49.9 |
| | Native, in use | 7.4 | 24.0 | 12.3 | 12.4 |
| iPhone 16 Pro, IL2CPP | Managed, in use after a GC | 0.5 | 8.9 | 21.4 | 21.5 |
| | Managed, highest | 0.5 | 9.2 | 41.0 | 42.0 and 40.3 |
| | Managed heap size | 0 | 11.5 | 47.1 | 47.0 |
| | Native, in use | 7.1 | 23.7 | 12.0 | 12.1 |

- After a GC the two libraries have about the same memory in use (managed plus native): 32 to 33 MB in UniSplines and 32 to 34 MB in Dreamteck. On the iPhone it is 32.6 MB against 33.4 MB.
- Almost all of it is data per mover: 2.4 to 2.5 KB in UniSplines (about 0.8 KB managed, 1.6 KB native) and 2.5 to 2.7 KB in Dreamteck (about 2 KB managed), on top of the GameObject.
- The tube mesh is 0.76 MB in UniSplines (12 683 vertices of 52 bytes, plus the indices) and 0.88 to 0.91 MB in Dreamteck (64 bytes per vertex).
- UniSplines needs less process memory: 44 to 48 MB at the highest point against 67 to 72 MB. Dreamteck makes about 2 MB of garbage per frame, so its managed heap grew to 47 to 50 MB in the first 75 frames, for 20 to 21 MB of live data. The UniSplines heap is 11 to 12 MB.
- Neither library kept growing. With Dreamteck the incremental GC ran 837 to 893 times in the 3 000 frames and the memory in use moved between 20 and 43 MB. UniSplines made no garbage and the GC did not run.
- The gap is 27 MB on the iPhone and 18 to 26 MB on the Mac builds. Two UniSplines runs differ by up to 0.2 MB on the iPhone and 1.3 MB on the Mac. Two Dreamteck runs differ by up to 5 MB.

Each number is the value with the scene minus the value of the empty scene in the same process, taken after the process memory stopped changing. Managed and native memory come from Unity's `Profiler` class (`GetMonoUsedSizeLong`, `GetMonoHeapSizeLong`, `GetTotalAllocatedMemoryLong`). Process memory is `phys_footprint` from the OS, which matched Unity's "System Used Memory" counter.

Limits: one scene on one Mac and one iPhone. GPU memory is only inside the process memory. When both libraries run in one process, the second reuses memory the first freed, so heap size and process memory are valid only with one library per process. The in-use numbers were the same in both orders.

### Rendering

The same player draws the meshes with the URP Lit material and one directional light, shadows off. The meshes do not change, so this measures only drawing. Both libraries build the same four cases from the knot spline, with the same vertex and triangle counts and one draw call per mesh:

| Case | Vertices | Triangles |
|---|---|---|
| Tube, the knot scene settings (10 sides) | 22 033 | 40 040 |
| Detailed tube (sample rate 20, 16 sides) | 340 357 | 640 640 |
| Detailed path (sample rate 20, 4 slices) | 100 105 | 160 160 |
| 16 detailed tubes in the same place | 5 445 712 | 10 250 240 |

The vertex size differs: 52 bytes in UniSplines and 64 bytes in Dreamteck. Both store a position, a normal, a tangent, a colour and one UV set. UniSplines stores the colour in 4 bytes and Dreamteck in 4 floats.

GPU time per frame in ms, from Unity's `FrameTimingManager`. The Mac columns have three runs and the iPhone columns two.

| Case | Mac, UniSplines | Mac, Dreamteck | iPhone 16 Pro, UniSplines | iPhone 16 Pro, Dreamteck |
|---|---|---|---|---|
| No mesh | 0.11 to 0.16 | | 1.4 to 1.5 | |
| Tube | 0.12 to 0.15 | 0.13 | 1.98 and 2.08 | 2.01 and 2.12 |
| Detailed tube | 0.22 to 0.24 | 0.25 to 0.26 | 4.83 and 4.98 | 5.00 and 5.00 |
| Detailed path | 0.18 to 0.19 | 0.19 | 3.49 and 3.49 | 3.50 and 3.51 |
| 16 detailed tubes | 2.8 to 3.1 | 3.4 to 3.7 | 25.1 and 25.1 | 26.3 and 26.3 |

- A mesh of the knot scene size costs almost nothing to draw. With one mesh the two libraries are the same, or Dreamteck is a little higher (up to 0.04 ms on the Mac and 0.2 ms on the iPhone).
- The 12 extra bytes per vertex show only under heavy load. With 10 million triangles Dreamteck needs about 20% more GPU time on the Mac and about 5% more on the iPhone.
- The whole frame agrees. With the 16 tubes the Mac frame took 2.2 to 2.5 ms with UniSplines and 2.6 to 3.0 ms with Dreamteck. On the iPhone it took 17.0 to 17.1 ms and 18.3 to 18.4 ms, so both missed 60 fps. With one mesh the Mac frame took 0.2 to 0.4 ms in every case, the same as with no mesh.
- The Mac render thread used 0.12 to 0.14 ms per frame for one mesh in both libraries, and 0.10 to 0.12 ms with no mesh.

The knot scene also ran with the lit material on its tube, on the Mac in the IL2CPP player, two runs. Here the tube changes every frame.

| | UniSplines | Dreamteck | Dreamteck, multithreaded, spline only |
|---|---|---|---|
| Spline work per frame | 1.04 and 1.05 ms | 6.24 and 6.30 ms | 6.27 and 6.98 ms |
| Whole frame with rendering | 1.27 and 1.28 ms | 7.99 and 8.02 ms | 7.93 and 8.76 ms |
| Render thread | 0.20 and 0.21 ms | 0.26 ms | 0.25 and 0.29 ms |

The spline work is the same as without the material. The render thread needs about 0.08 ms more than for the still tube in UniSplines and about 0.14 ms more in Dreamteck, the cost of sending the changed mesh to the GPU.

Method: 600 frames per case after 30 warm-up frames, median per run. Release builds, vSync off. The Mac window is 1280 x 720 with no frame cap and uses the PC quality level, which draws each mesh twice per frame. The iPhone runs at 60 fps on its full screen, 1206 x 2622, with the Mobile level, which draws it once.

Limits: one material, no shadows, no textures. The 16 tubes are in the same place, so they load the vertex work and add almost no pixels. On the Mac the GPU time of a frame can be longer than the frame, because with vSync off the frames overlap on the GPU. The iPhone runs a light GPU load at a lower clock, so its small cases look more expensive than they would in a busy game. The iPhone render thread time is not given, because it includes the wait for the next frame in some runs. The moving scene with rendering was not run on the iPhone.

## Editor benchmarks

![Editor benchmark speed](assets/benchmark-speed.png)

The sections below give the numbers behind this chart. They are editor numbers, so the gap to Dreamteck is larger than in a player build.

## Evaluation

Single calls from managed code. "16" and "1 000" are the point counts of the test splines.

| Query | Time |
|---|---|
| Position, 16 points | 23 ns |
| Position, 1 000 points | 23 ns |
| Full sample (position, forward, up, size, colour), 16 points | 37 ns |
| Full sample, 1 000 points | 36 ns |

With `SampleMode.Uniform` a position costs 28 to 33 ns and a full sample 44 to 50 ns.

Batch calls, per element, on a batch of 100 000:

| Query | 16 points | 1 000 points |
|---|---|---|
| Position | 2.2 ns | 2.2 ns |
| Full sample | 4.5 ns | 4.8 ns |
| Full sample, minimal-twist frames | 36 ns | 38 ns |
| Position at a distance | 14.6 ns | 16.2 ns |
| Full sample at a distance | 21.8 ns | 24.0 ns |
| Position, `SampleMode.Uniform` | 16.3 ns | 17.3 ns |
| Full sample, `SampleMode.Uniform` | 18.5 ns | 19.8 ns |
| Full sample from baked samples (cached) | | 11.7 to 15.6 ns |

Distance queries, single calls:

| Query | Time |
|---|---|
| Distance to parameter (`GetPercent`) | 16 to 21 ns |
| Parameter to distance (`GetDistance`) | 23 to 26 ns in 0.1.0, 1.4 to 2.4 ns more in 0.2.0 |
| `Travel` | 38 to 44 ns |

## Nearest point

"Wrong" means the returned point is more than 0.001 units farther from the query than the exact result.

| Points | Exact call |
|---|---|
| 16 | 0.22 µs, 0 wrong |
| 100 | 0.37 µs, 0 wrong |
| 1 000 | 0.44 µs, 0 wrong |
| 10 000 | 0.78 µs, 0 wrong |

The cached scan of baked samples takes 0.15 µs at 16 points, 0.78 µs at 100 and 7.7 µs at 1 000. It is less accurate, so use the exact call.

## Rebuild after an edit

Time to move one point and rebuild.

| Points | Catmull-Rom | With baked samples | `SampleMode.Uniform` with samples |
|---|---|---|---|
| 100 | 1.9 µs | 2.5 µs | 27 µs |
| 1 000 | 3.0 µs | 5.1 µs | 256 µs |
| 10 000 | 15.5 µs | 29 µs | 2.5 ms |

- `SampleMode.Uniform` re-bakes every sample when a point moves. If you edit a long spline every frame, use Parametric or Adaptive.
- Full rebuild of a 1 000-point spline: 0.39 ms without samples, 0.57 ms with them.
- Moving or rotating the transform of a 1 000-point spline: 19 µs. Changing its scale is a full rebuild.
- Appending one point and removing the first on a 1 000-point spline: 11 µs (35 µs with baked samples).
- Blending 1 000 points: 31 µs for the blend, 0.61 ms with the rebuild.

## The update step

| Case | Time per step |
|---|---|
| 1 000 world-space splines, nothing changed | 0.01 µs |
| 1 000 local-space splines whose transforms are tracked | 53 µs |
| 100 splines of 20 points, one point moved in each | 0.36 ms on the main thread, 0.13 ms with jobs |
| 100 splines of 500 points, all points set | 28.7 ms on the main thread, 3.0 ms with jobs |

Jobs are used when two or more splines with at least 50 samples each are dirty in the same step.

## Tracers

| Case | Time per frame |
|---|---|
| 1 000 movers, batched job | 0.08 ms |
| 10 000 movers, batched job | 0.28 ms (28 ns each) |
| 10 000 movers, batched job, triggers on | 0.46 ms |
| 10 000 movers, one component at a time | 3.5 ms (352 ns each) |
| 1 000 snappers | 0.73 ms |

Movers and plain anchors in Transform mode are batched. Rigidbody modes, snappers and anchors that follow another tracer run one at a time.

## Meshes

Rebuild time, job plus upload.

| Mesh | One thread | Parallel |
|---|---|---|
| Tube, 1 000 rings, 16 sides (17 017 vertices) | 0.39 ms | 0.15 ms |
| Tube, 10 000 rings, 16 sides (170 017 vertices) | 4.1 ms | 0.94 ms |
| Path, 10 000 rings, 4 slices | 1.0 ms | 0.43 ms |
| Line, 10 000 samples | 0.30 ms | 0.29 ms |
| Extrude, 1 000 copies of a 496-vertex mesh (496 000 vertices) | 30 ms | 4.2 ms |
| Loft, 4 rails, 1 000 samples, 8 subdivisions | 1.2 ms | 0.35 ms |

Surface fill: a convex outline of 1 000 samples takes 8 µs and 5 000 samples 42 µs. A star outline takes 0.58 ms at 1 000 samples and 12.8 ms at 5 000.

## Other components

| Case | Time |
|---|---|
| Particles, 10 000 | 5.9 ns per particle added to the simulation step |
| `SplineObjects`, 1 000 objects, full update | 99 µs |
| `SplineObjects`, 10 000 objects, full update | 0.87 ms |
| `SplineInstances` fill | 47 to 52 ns per instance (4.7 to 5.0 ms for 100 000) |
| Bender, one thread | 42 to 49 ns per vertex |
| Bender, parallel | 12 ns per vertex at 10 000 vertices, 5 ns at 100 000 |
| Box collider chain, 1 000 colliders | 100 µs |
| Capsule collider chain, 1 000 colliders | 119 µs |
| 2D polygon collider, path mode, 1 000 samples | 0.95 ms |
| 2D edge collider, 1 000 samples | 0.53 ms |

## Accuracy

| Measure | Result |
|---|---|
| Segment length against a high-order reference | at most 3e-7 relative |
| Distance to parameter, table only | p99 7e-6, maximum 9.6e-6 of the segment length |
| Same with one Newton step (`RefineArcLength`) | p99 1.4e-7, maximum 1.9e-6, the float limit of the parameter |
| Frame against an RK4 integration of the frame equation | median 4.7e-6 rad, maximum 3.4e-4 rad (0.02 degrees) |
| Up vector at control points against the authored normal | within 3.3e-6 rad |
| Nearest point, queries that did not return the nearest point | 0 of about 6 000 |
| Nearest point, distance above the reference | at most 2.4e-5 of the extent |
| Bend on a circular arc | position 1.7e-6 units, normal 2.4e-5 |
| Bend normals against a finite-difference Jacobian | within 6.4e-5 |
| Extrusion against the analytic bend on a circle | position 1.1e-4, normal 9.1e-5 |
| Extrusion against finite differences with a rolling frame | 5.4e-4 |
| Total twist on random test splines, minimal twist against interpolated | Bézier 16.2 against 36.8 rad, Catmull-Rom 19.6 against 31.8, B-spline 19.4 against 26.6 |

Near cusps the minimal-twist frame error rises to 0.03 to 0.08 rad.

## Dreamteck Splines

Dreamteck Splines 3.0.6 on the same points, with its defaults: sample rate 10, multithreading off. Dreamteck reads baked samples by default. `EvaluateMode.Calculate` evaluates the curve itself, like UniSplines does.

| Query, single call | Dreamteck, cached | Dreamteck, `Calculate` | UniSplines |
|---|---|---|---|
| Position, 16 points | 40 ns | 219 ns | 23 ns |
| Position, 1 000 points | 40 ns | 217 ns | 23 ns |
| Full sample, 16 points | 115 ns | 364 ns | 37 ns |
| Full sample, 1 000 points | 116 ns | 363 ns | 36 ns |
| `Travel` by 1% of the length, 16 / 1 000 points | 99 ns / 1.4 µs | | 38 / 44 ns |
| Distance to percent (`Travel` from the start), 16 / 1 000 points | 1.1 / 63 µs | | 16 to 21 ns |
| Percent to distance (`CalculateLength(0, p)`), 16 / 1 000 points | 0.91 / 53 µs | | 23 to 26 ns |
| Whole length (`CalculateLength()`), 16 / 1 000 points | 1.7 / 106 µs | | stored, read as a property |

Nearest point, on 1 000 random queries:

| Points | Dreamteck, default (cached) | Dreamteck, `Calculate`, 4 subdivisions | Dreamteck, `Calculate`, 8 subdivisions | UniSplines exact, same queries |
|---|---|---|---|---|
| 16 | 6.1 µs, 5.7% wrong | 37.9 µs, 0% wrong | 74.3 µs, 0% wrong | 0.21 µs |
| 100 | 35.6 µs, 9.2% wrong | 37.3 µs, 1.9% wrong | 73.4 µs, 1.9% wrong | 0.34 µs |
| 1 000 | 349 µs, 8.8% wrong | 36.7 µs, 0% wrong | 72.8 µs, 0% wrong | 0.42 µs |

Edits:

| Points | Dreamteck, `SetPointPosition` | Dreamteck, `RebuildImmediate()` | UniSplines, move one point, baked samples | UniSplines, full rebuild, baked samples |
|---|---|---|---|---|
| 100 | 37 µs | 0.33 ms | 2.5 µs | |
| 1 000 | 249 µs | 3.3 ms | 5.1 µs | 0.57 ms |
| 10 000 | 2.4 ms | 32.6 ms | 29 µs | |

Movers (Dreamteck followers) and meshes:

| Case | Dreamteck | UniSplines |
|---|---|---|
| 1 000 followers, one frame | 0.59 ms (593 ns each) | 0.08 ms batched, 0.33 ms one component at a time |
| 10 000 followers, one frame | 6.5 ms (646 ns each) | 0.28 ms batched, 3.5 ms one component at a time |
| Tube, 1 000 rings, 16 sides (17 017 vertices) | 6.1 ms | 0.39 ms on one thread, 0.15 ms parallel |
| Tube, 10 000 rings, 16 sides (170 017 vertices) | 60 ms | 4.1 ms on one thread, 0.94 ms parallel |
| Path, 10 000 rings, 4 slices (50 005 vertices) | 25 ms | 1.0 ms on one thread, 0.43 ms parallel |

Every Dreamteck operation above made 0 allocations after warm-up.

Single rebuilds with multithreading on, in play mode in the editor. "Total" is the time until the result is applied.

| Case | Multithreading off | On, total | On, main-thread part |
|---|---|---|---|
| Spline full rebuild, 1 000 points | 3.3 ms | 3.3 ms | 0.02 ms |
| Spline full rebuild, 10 000 points | 32.7 ms | 33.3 ms | 0.03 ms |
| Tube, 1 000 rings, 16 sides | 6.0 ms | 5.9 ms | 2.9 ms |
| Tube, 10 000 rings, 16 sides | 60.0 ms | 60.2 ms | 29.2 ms |
| Path, 10 000 rings, 4 slices | 25.2 ms | 25.2 ms | 7.7 ms |

Multithreading does not make a single rebuild faster. It moves part of the work off the main thread. Outside play mode the option does nothing, so the other tables in this section are the same with it on.

## Allocations per operation

Managed allocations per call after warm-up.

| Case | UniSplines | Dreamteck Splines 3.0.6 |
|---|---|---|
| Position, one call, 1 000 points | 0 | 0 |
| Nearest point, 1 000 points | 0 | 0 |
| Move one point and rebuild, 1 000 points | 0 | 0 |
| Tube mesh rebuild, 1 000 rings, 16 sides | 0 on one thread and parallel | 0 |
| 1 000 objects at constant speed, one frame | 0 (batched movers) | 0 |
| A 100-point spline gets one more point, then the spline and a 16-sided tube are rebuilt, per step | 0 | 11 allocations, 2.65 MB |

The last row is from play mode. In edit mode `SplineContainer` copies its points into the serialized array, so the same step makes 1 allocation.

## Entities

With `com.unity.entities` 1.5.0, 10 000 entities with `SplineFollow` took 0.13 ms per world update and 100 000 took 0.88 to 0.90 ms.

## What was not measured

- Player builds of anything but the knot scene and the rope benchmark, other CPUs, other iPhones, other Android phones and consoles.
- Dreamteck followers with triggers.
- Memory in other scenes, and GPU memory on its own.
- Rendering with shadows, textures or other materials, and rendering of the other mesh generators.

## How to run the benchmarks

The benchmark tests are in `Packages/com.unisplines.core/Tests/Performance` (assembly `UniSplines.Tests.Performance`, editor only).

1. Add `"com.unisplines.core"` to the `testables` list in `Packages/manifest.json`.
2. Install `com.unity.test-framework` and `com.unity.test-framework.performance`.
3. Open Window > General > Test Runner, choose EditMode and run the `UniSplines.Tests.Performance` tests.

The comparison benchmarks against Dreamteck Splines are not included in the repository.
