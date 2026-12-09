---
title: Modifiers, triggers, nodes
nav_order: 9
---

# Modifiers, triggers, nodes

| Feature | Does |
|---|---|
| [Sample modifiers](#sample-modifiers) | Change offset, rotation, size, colour or speed in a region of the spline. |
| [Triggers](#triggers) | Raise an event when something crosses a place on the spline. |
| [Nodes](#nodes) | Tie points of one or more splines together. |

## Sample modifiers

![Sample modifiers](assets/modifiers.gif)

Use them to change one part of a result without moving points, like a wider stretch of road, a banked corner or a slow zone for movers.

Every `SplineConsumer` can change the samples it reads. A modifier is a list of entries, and each entry applies to a region of the clip.

```csharp
var region = new ModifierRegion(0.2, 0.6, 0.25f, 0.75f, 1f);
consumer.OffsetModifier.Keys = new[] { new OffsetKey(region, new float2(1f, 0f)) };
consumer.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.0, 1.0), 0.5f) };
```

| `ModifierRegion` field | Type | Meaning |
|---|---|---|
| `Start`, `End` | `double` | The region in clip percent. `Start` greater than `End` wraps over the seam. |
| `CenterStart`, `CenterEnd` | `float` | The inner range of full strength, as a fraction of the region (0 to 1). |
| `Blend` | `float` | The strength in the inner range. |

The weight is 0 outside the region and `Blend` in the inner range, with a smoothstep falloff between. Each modifier also has a `Blend` property (0 to 1) that scales all its entries. Read and change entries with `KeyCount`, `GetKey(index)`, `SetKey(index, key)`, `AddKey(key)` and `RemoveKey(index)`. `AddKey` and `RemoveKey` allocate a new array. If you edit the `Keys` array in place, call `SetDirty()` on the modifier.

| Modifier | Entry type | Entry data | Effect |
|---|---|---|---|
| `OffsetModifier` | `OffsetKey` | `float2 Offset` | Moves the sample sideways (x) and up (y) in its own frame. |
| `RotationModifier` | `RotationKey` | `float3 Rotation` in degrees, or a `Transform Target` | Turns the frame. With a target, the frame looks at it. |
| `ColorModifier` | `ColorKey` | `Color`, `ColorModifierMode` | `Lerp`, `Multiply`, `Add` or `Subtract` the colour. |
| `SizeModifier` | `SizeKey` | `float Size` | Adds to the size. |
| `SpeedModifier` | `SpeedKey` | `float Value`, `SpeedModifierMode` | `Add` to or `Multiply` the speed of a `SplineMover`. |
| `MeshScaleRegion` | `MeshScaleKey` | `float3 Scale` | Scales the generated mesh along the region. Mesh generators only. |

Offset, rotation, colour and size modifiers belong to every `SplineConsumer`. They apply in that order: rotation, offset, size, colour. Use `consumer.ModifySample(ref sample)` to apply them to a sample you evaluated yourself. The speed modifier belongs to `SplineMover`, and the mesh scale modifier to mesh generators.

On a generated mesh, a colour modifier changes the vertex colours, so you need a shader that reads them. See the [limits on the mesh generators page](mesh-generators.md#limits).

## Triggers

![Triggers](assets/markers.gif)

Use them when something should happen at a place on the path, like opening a door, playing a sound or counting a lap.

A trigger (`SplineMarker`) is a position on the spline that raises an event when something crosses it. Triggers live in named groups (`MarkerGroup`) on the container.

```csharp
var group = spline.AddMarkerGroup("Checkpoints");
var trigger = group.AddTrigger(0.5, TriggerType.Forward);
trigger.AddListener(() => Debug.Log("halfway"));
mover.UseTriggers = true;
```

| `SplineMarker` property | Type | Default | Meaning |
|---|---|---|---|
| `Name` | `string` | "Trigger" | Label. |
| `Position` | `double` | 0 | Percent on the spline. |
| `Type` | `TriggerType` | `Both` | `Both`, `Forward` or `Backward`. |
| `WorkOnce` | `bool` | false | Fire only once until reset. |
| `Enabled` | `bool` | true | Switch the trigger off. |
| `Color` | `Color` | white | Editor colour. |
| `OnCross` | `UnityEvent` | empty | Inspector event. |

`AddListener` and `RemoveListener` take a `UnityAction` or a `UnityAction<SplineConsumer>` that receives the consumer that crossed. `RemoveAllListeners()` clears both kinds. `Reset()` clears the once-flag.

`MarkerGroup` has `Name` (default "Triggers"), `Enabled`, `Color`, `TriggerCount`, `GetTrigger`, `AddTrigger`, `RemoveTrigger`, `GetTriggers(from, to, results)` and `Reset`. The container has `MarkerGroupCount`, `GetMarkerGroup`, `AddMarkerGroup`, `RemoveMarkerGroup`, `CheckTriggers` and `ResetTriggers`. Tracers check triggers for you. To check by hand:

```csharp
spline.CheckTriggers(0.2, 0.7);                                    // all groups
spline.CheckTriggers(1, 0.2, 0.7);                                 // group 1
spline.CheckTriggers(0.9, 0.1, Direction.Forward, true, consumer); // across the seam of a closed spline
```

The first two forms do not cross the seam. The one with `wrapped` set to true does. A trigger at `p` fires when `p` is after the start of the move and up to its end, so a trigger at the exact start does not fire. A step longer than the clip fires each trigger at most once. See [Tracers](tracers.md#triggers) and, for the Scene view handles, [Editor](editor.md).

## Nodes

![SplineNode](assets/nodes.gif)

Use them where splines have to stay connected, like road crossings or the switches of a railway.

A `SplineNode` ties points of one or more splines to one transform. Moving the node moves the points, and moving a bound point moves the node. Add it from GameObject > UniSplines > Spline Node.

```csharp
node.AddConnection(splineA, 3);
node.AddConnection(splineB, 0, invertTangents: true);
node.Type = NodeType.Smooth;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Type` | `NodeType` | `Smooth` | `Smooth` copies the size, colour, normal, tangent mode and tangents of the moved point to the others. `Free` copies only the position. |
| `TransformNormals` | `bool` | true | Rotating the node rotates the normals of bound points. |
| `TransformSize` | `bool` | true | Scaling the node scales the sizes. |
| `TransformTangents` | `bool` | true | Rotating the node rotates the tangents. |

Members: `ConnectionCount`, `GetConnection`, `GetConnections(List<Connection>)`, `HasConnection`, `AddConnection(spline, pointIndex, invertTangents)` and `RemoveConnection`. A `SplineNode.Connection` has `Spline`, `PointIndex` and `InvertTangents`. A point belongs to one node at most. Adding it to another removes it from the first.

On the container: `ConnectNode(node, pointIndex)`, `DisconnectNode(pointIndex)`, `GetNode(pointIndex)`, and `GetJunctions` for the other connections of the node at a point, or for a sorted list of `SplineJunction` in a percent range. Tracers use these to raise `OnNode`. See [Tracers](tracers.md#junctions).

Limits: Undo does not restore node bindings after point indices shift. Operations that replace all points (mirror, shape and preset Apply in the editor) drop bindings past the new point count.
