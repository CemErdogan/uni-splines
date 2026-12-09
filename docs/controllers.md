---
title: Controllers
nav_order: 7
---

# Controllers

Controllers put particles, objects and GPU instances on a spline. `SplineLength` and `SplineBlend` are on this page too. Timings are on the [performance page](performance.md).

| Component | Does |
|---|---|
| [`SplineParticles`](#splineparticles) | Moves the particles of a `ParticleSystem` along the spline. |
| [`SplineObjects`](#splineobjects) | Places game objects along the spline. |
| [`SplineInstances`](#splineinstances) | Draws many copies of a mesh without game objects. |
| [`SplineLength`](#splinelength) | Raises events when the spline length passes a value. |
| [`SplineBlend`](#splineblend) | Blends the spline between stored shapes. |

## Components

### SplineParticles

![SplineParticles](assets/particles.gif)

Use it for effects that follow a path: energy in a cable, sparks along a rail or leaves in the wind.

It moves the particles of a `ParticleSystem` on the same object in a Burst job.

```csharp
var particles = psObject.AddComponent<SplineParticles>();
particles.Spline = spline;
particles.EmitPoint = EmitPoint.Random;
particles.MotionType = MotionType.FollowForward;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `EmitPoint` | `EmitPoint` | `Random` | Where a new particle starts: `Beginning`, `Ending`, `Ordered` or `Random`. |
| `MotionType` | `MotionType` | `UseParticleSystem` | `UseParticleSystem` keeps the system's own velocity. `FollowForward` and `FollowBackward` move the particle along the spline. `ByNormal` sends it along the sample's up vector, and `ByNormalRandomized` in a random direction around the spline. |
| `ApplySampleSize` | `bool` | false | Set the particle size from the sample at birth. |
| `ApplySampleColor` | `bool` | false | Set the particle colour from the sample at birth. |
| `CustomDataStream` | `ParticleSystemCustomData` | `Custom1` | The custom data stream the component stores its state in. |

The custom data stream must be free. If the system's Custom Data module uses it, the controller does nothing. Between samples the path is linear.

### SplineObjects

![SplineObjects](assets/objects.gif)

Use it when each copy has to be a real game object, like street lamps with lights or pickups with colliders.

It places game objects, either instantiated from prefabs or taken from the children. The [placement settings](#placement-settings) are shared with `SplineInstances`.

```csharp
var objects = go.AddComponent<SplineObjects>();
objects.Prefabs = new[] { lampPrefab };
objects.Count = 20;
objects.Spline = spline;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `ObjectMethod` | `ObjectMethod` | `Instantiate` | `Instantiate` creates copies of `Prefabs`. `GetChildren` adopts the existing children. |
| `Prefabs` | `GameObject[]` | empty | The prefab list. |
| `Iteration` | `Iteration` | `Ordered` | `Ordered` cycles through the prefabs. `Random` picks with `Seed`. |
| `DelayedSpawn` | `bool` | false | In play mode, create missing objects one after another. |
| `SpawnDelay` | `float` | 0.05 | Seconds between spawns when delayed. |

Read-only: `ObjectCount`, `PendingSpawns`, `GetObject(index)`. `Respawn()` destroys and recreates the objects.

### SplineInstances

![SplineInstances](assets/instances.gif)

Use it for a large number of copies that are only drawn, like grass, pebbles or rail sleepers.

It draws one mesh many times with GPU instancing and creates no game objects. The [placement settings](#placement-settings) are shared with `SplineObjects`.

```csharp
var instances = go.AddComponent<SplineInstances>();
instances.Mesh = mesh;
instances.Material = instancedMaterial;
instances.Count = 5000;
instances.Spline = spline;
```

| Property | Type | Default | Meaning |
|---|---|---|---|
| `Mesh` | `Mesh` | none | The mesh. |
| `Material` | `Material` | none | A material with GPU instancing enabled. |
| `SubMesh` | `int` | 0 | Submesh index. |
| `ShadowCasting` | `ShadowCastingMode` | `On` | Shadow mode. |
| `ReceiveShadows` | `bool` | true | Receive shadows. |
| `Layer` | `int` | 0 | Render layer. |

Read-only: `InstanceCount`, `Bounds`, `Matrices`.

### SplineLength

Use it when something should happen at a certain length, like a rope that warns you when it's stretched too far.

It measures the spline's length over the clip range and raises events when the length passes a value.

```csharp
var length = go.AddComponent<SplineLength>();
length.Spline = spline;
var e = new LengthEvent(50f, LengthEventMode.Growing);
e.OnCross.AddListener(OnLong);
length.Events.Add(e);
```

`Length` is the current length. `LengthEvent` has `TargetLength`, `Mode` (`Growing`, `Shrinking` or `Both`, default `Both`) and a `UnityEvent` called `OnCross`. The first measurement fires no event. Changes made while the component is disabled fire none either.

### SplineBlend

![SplineBlend](assets/morph.gif)

Use it to animate between shapes you made in advance, like a gate that opens or a tentacle with a few poses.

It blends a spline between stored shapes (channels). It must sit on the same object as the `SplineContainer`, and all channels need the same number of points.

```csharp
var blend = spline.gameObject.AddComponent<SplineBlend>();
blend.AddChannel("Base");
// edit the spline
blend.AddChannel("Open");
blend.SetWeight(1, 0.5f);
```

| Member | Meaning |
|---|---|
| `AddChannel(name)` | Stores the spline's current points as a new channel. The first channel is the base. |
| `RecordChannel(index)` | Stores the current points again into an existing channel. |
| `RemoveChannel(index)`, `ChannelCount`, `GetChannelName`, `SetChannelName` | Manage channels. |
| `SetWeight(index, weight)`, `GetWeight(index)` | Weight of a channel from 0 to 1. The base (index 0) has no weight. |
| `SetInterpolation(index, mode)` | `Linear` (default) or `Spherical`. |
| `SetCurve(index, curve)` | Remaps the weight with an `AnimationCurve`. |
| `IsChannelValid(index)`, `GetPointCount(index)` | Check a channel's point count against the base. |
| `Apply()` | Blends now and writes the points to the spline. |
| `Cycle`, `CycleWrap`, `CycleUpdateMode`, `CycleDuration`, `CycleTime` | Plays through the channels over time. `CycleWrap` is `Default` (stop), `Loop` or `PingPong`. Defaults: off, `Default`, `Update`, 1 second. |

Each weighted channel adds its difference from the base. `Spherical` turns the points around the centroid of the base points.

## Placement settings

`SplineObjects` and `SplineInstances` both derive from `SplinePlacement` and share these settings.

| Property | Type | Default | Meaning |
|---|---|---|---|
| `SpawnMethod` | `SpawnMethod` | `Count` | `Count` places `Count` items. `PerPoint` places one per spline point. |
| `Count` | `int` | 10 | Number of items. |
| `Positioning` | `Positioning` | `Stretch` | `Stretch` spreads the items over the whole clip. `Clip` puts them one after another with gaps and hides those past the end. |
| `Uniform` | `bool` | true | Space `Stretch` items by distance instead of by percent. |
| `EvaluateOffset` | `double` | 0 | Shifts all items along the spline, in percent. |
| `MinObjectDistance`, `MaxObjectDistance` | `float` | 1, 1 | In `Clip` positioning, the gap before each item is random between the two, in world units. |
| `Seed` | `uint` | 1 | Seed for all random values. |
| `Offset`, `Rotation`, `Scale` | `float3` | zero, zero, one | Fixed offset in the sample frame (right, up, forward), Euler angles in degrees, and scale. |
| `RandomizeOffset`, `RandomizeRotation`, `RandomizeScale` | `bool` | false | Pick each value between the `Min...` and `Max...` properties instead. |
| `MinOffset`, `MaxOffset`, `MinRotation`, `MaxRotation`, `MinScale`, `MaxScale` | `float3` | zero, zero, zero, zero, one, one | The random ranges. |
| `UniformScale` | `bool` | true | One random scale value for all axes. |
| `ApplyRotation` | `bool` | true | Align items to the sample frame. |
| `ApplyScale` | `bool` | false | Multiply the scale by the sample size. |
| `ShellOffset` | `bool` | false | Turn the offset's XY part to a random angle around the spline, keeping its length. |
| `RotateByOffset` | `bool` | false | Roll each item around the spline so its up direction points along its offset. |
| `OffsetRule`, `RotationRule`, `ScaleRule` | `PlacementRule` | none | Rule assets that replace the fixed values. |

`PoseCount` and `GetPose(index)` give the computed poses (`PlacementPose` with `Position`, `Rotation`, `Scale` and `Visible`). The offset, rotation, size and colour modifiers of the consumer are applied to them.

### Rules

`PlacementRule` is a `ScriptableObject` with `GetOffset`, `GetRotation` and `GetScale`, each taking the item index and count. `SineRule` (`Axis`, `Amplitude`, `Frequency`, `Phase`) and `SpiralRule` (`Radius`, `Turns`, `Phase`) are built in and run inside the Burst job. Your own rules run once per item on the main thread. The built-in rules rebuild their controllers when you set a property. In your own rule, call `NotifyChanged()` after a value changes.
