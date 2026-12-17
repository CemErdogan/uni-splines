# UniSplines

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Unity 6](https://img.shields.io/badge/Unity-6000.0%2B-black.svg)](https://unity.com/releases/editor/archive)
[![Docs](https://img.shields.io/badge/docs-GitHub%20Pages-2a9d8f.svg)](https://cemerdogan.github.io/uni-splines/)

Fast splines for Unity 6. They run in Burst and make no GC allocations after warm-up.

![](docs/assets/hero.gif)

## Features

- Faster than Dreamteck Splines in [the benchmarks](docs/performance.md)
- No GC allocations after warm-up, also when you change the spline every frame
- Bézier, Catmull-Rom, B-spline and linear splines
- Batched movers: 10 000 objects move in 0.28 ms (editor, Apple M4 Max)
- Mesh generators: line, path, tube, surface, extrude, waveform, loft
- Fit a spline to a simulated rope or chain every frame, see [simulation-driven splines](docs/simulation-driven-splines.md)
- Particles, object spawning, bending and morphing
- 2D and 3D colliders, and text along a spline
- Modifiers, triggers and junctions
- Scene editor for drawing and editing splines
- Optional Entities support

## Documentation

Visit [cemerdogan.github.io/uni-splines](https://cemerdogan.github.io/uni-splines/) for the full documentation.

## Video tutorials

A short [YouTube tutorial series](https://www.youtube.com/playlist?list=PLU7x4Pd8HEoU) shows how to install the package, edit splines in the Scene view, build meshes and make a physics rope.

## Performance

Both libraries ran the same scene: a spline that changes every frame, a tube rebuilt every frame and about 10 000 objects moving along it. Tests ran on an Apple M4 Max and an iPhone 16 Pro, against Dreamteck Splines 3.0.6.

![](docs/assets/benchmark-speed-chart.svg)

![](docs/assets/benchmark-allocations-chart.svg)

See [performance](docs/performance.md) for all the numbers and how they were measured.

## Installation

*Requires Unity 6000.0+*

### Install via UPM (using Git URL)

1. In Unity 6.3, open Window > Package Management > Package Manager. In older Unity 6 versions it is Window > Package Manager.
2. Click "+", choose "Install package from git URL" ("Add package from git URL" in older versions) and paste:
```
https://github.com/CemErdogan/uni-splines.git?path=/Packages/com.unisplines.core
```

Or add this line to `Packages/manifest.json`:

```json
"com.unisplines.core": "https://github.com/CemErdogan/uni-splines.git?path=/Packages/com.unisplines.core",
```

To pin a release, add `#v0.2.0` to the end of the URL.

## Basic usage

Add this script to an empty GameObject and press Play:

```csharp
using Unity.Mathematics;
using UnityEngine;
using UniSplines;

public class Demo : MonoBehaviour
{
    void Start()
    {
        var spline = gameObject.AddComponent<SplineContainer>();
        spline.SetPoints(new[]
        {
            new ControlPoint(new float3(0f, 0f, 0f)),
            new ControlPoint(new float3(5f, 0f, 5f)),
            new ControlPoint(new float3(10f, 0f, 0f)),
            new ControlPoint(new float3(15f, 0f, 5f))
        });

        var car = new GameObject("Car").AddComponent<SplineMover>();
        car.Spline = spline;
        car.Speed = 4f;
    }
}
```

You can also draw splines in the Scene view. Add a `SplineContainer`, choose Create in its inspector toolbar and click to add points.

See [getting started](docs/getting-started.md) for more information.

## Samples

Import them from the Samples tab of the package in the Package Manager.

I work on prototyping teams, and I always need to build different kinds of gameplay mechanics. I wanted a tool that is fast and flexible, so I don't have to write a new one every time. In my eyes splines can do almost anything, so each sample is a different mechanic built with the same tool.

### Showcase

![](docs/assets/showcase.gif)

### Snake

![](docs/assets/snake.gif)

### Beads

![](docs/assets/beads.gif)

### Ropes

![](docs/assets/ropes.gif)

### Train

![](docs/assets/train.gif)

### Tentacles

![](docs/assets/tentacles.gif)

## Status

About 3 200 automated tests pass (1 896 edit-mode, 1 219 play-mode, 35 TextMeshPro and 36 Entities), but the code is new. The knot benchmark has run in player builds on the Mac and an iPhone 16 Pro. A rope benchmark has run in release IL2CPP players on an iPhone 16 Pro and a Huawei P smart 2019 (Android).

See [status](docs/status.md) for what is verified and what is not.

## Credits

UniSplines is an independent implementation. No Dreamteck code is copied. Many method and enum names follow [Dreamteck Splines](https://github.com/Dreamteck/splines) (Apache License 2.0) on purpose, so moving a project is easier. See [third party notices](Packages/com.unisplines.core/Third%20Party%20Notices.md).

The math is based on published papers and articles. See [references](docs/mathematics.md#references) for the list.

Claude Code was used during the development of this project.

## License

MIT. See [NOTICE](NOTICE.md) for files that have another license.

UniSplines is an independent project. It is not affiliated with or endorsed by Unity Technologies or Dreamteck.
