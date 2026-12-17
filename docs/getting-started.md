---
title: Getting started
nav_order: 2
---

# Getting started

The [YouTube tutorial series](https://www.youtube.com/playlist?list=PLU7x4Pd8HEoU) shows these steps in the editor.

## Install

In Unity 6.3 open Window > Package Management > Package Manager, click "+", choose "Install package from git URL" and enter the URL below. Older Unity 6 versions use Window > Package Manager and "Add package from git URL".

```
https://github.com/CemErdogan/uni-splines.git?path=/Packages/com.unisplines.core
```

To pin a release, add `#v0.2.0` to the end of the URL.

Unity installs the dependencies for you. The Entities and TextMeshPro assemblies compile only when `com.unity.entities` or TextMeshPro are in the project. See [Entities](entities.md).

## First spline in the editor

![SplineContainer](assets/editor-container.png)

1. Choose GameObject > UniSplines > Spline. A child object with a `SplineContainer` is created and selected.
2. In the inspector toolbar choose Create, then click in the Scene view. Each click adds a point, and a click on the curve inserts one between two points (hold Shift to append instead). The default placement plane is Y. See [Editor](editor.md) for the other placement modes.
3. Choose Select or the Move tool to adjust the points. The default type is Catmull-Rom. Change `Type` in the inspector for Bézier, B-spline or linear.

## First spline from code

```csharp
using Unity.Mathematics;
using UnityEngine;
using UniSplines;

public class FirstSpline : MonoBehaviour
{
    void Start()
    {
        var spline = gameObject.AddComponent<SplineContainer>();
        spline.SetPoints(new[]
        {
            new ControlPoint(new float3(0f, 0f, 0f)),
            new ControlPoint(new float3(5f, 0f, 5f)),
            new ControlPoint(new float3(10f, 0f, 0f))
        });

        CurveSample sample = spline.Evaluate(0.5);
        Debug.Log(sample.Position);
        Debug.Log(spline.Length);
    }
}
```

`SetPoints` takes world-space points. Pass `SplineSpace.Local` as the second argument for local points. You can query the spline right after a change.

## First mover

Add a `SplineMover` to any object, drag the spline into its `Spline` field and press Play. The object moves along the spline at `Speed` world units per second and faces the direction of travel.

```csharp
var mover = new GameObject("Car").AddComponent<SplineMover>();
mover.Spline = spline;
mover.Speed = 10f;
mover.Wrap = FollowWrap.Loop;
```

`FollowWrap.Default` stops at the end, `Loop` starts again and `PingPong` turns around. More in [Tracers](tracers.md).

## First mesh

Create a child object under the spline and add a `SplineTube` to it. Unity adds a `MeshFilter` and a `MeshRenderer`. Assign a material to the renderer, then drag the spline into the `Spline` field. The mesh is on a child on purpose, see [component layout](concepts.md#component-layout).

```csharp
var child = new GameObject("Tube");
child.transform.SetParent(spline.transform, false);
var tube = child.AddComponent<SplineTube>();
tube.Spline = spline;
tube.Sides = 16;
tube.Size = 0.5f;
```

`Size` is the diameter, multiplied by the point size at each sample. More in [Mesh generators](mesh-generators.md).

## Samples

Import the optional samples from the Package Manager's Samples tab. Showcase is the best start: one scene with a station for each feature.

## Next

Read [Concepts](concepts.md) before you write code that moves objects. The meaning of a parameter depends on the sample mode.
