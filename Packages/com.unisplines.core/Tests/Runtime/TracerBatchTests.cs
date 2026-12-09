using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class TracerBatchTests : TracerTestBase
    {
        sealed class Scene
        {
            public readonly List<SplineContainer> Splines = new List<SplineContainer>();
            public readonly List<SplineTracker> Tracers = new List<SplineTracker>();
            public readonly Dictionary<SplineTracker, List<string>> Logs = new Dictionary<SplineTracker, List<string>>();
            public Transform LookTarget;
            public int Frame;
        }

        Scene Build(bool batched)
        {
            var scene = new Scene();
            scene.LookTarget = Create("LookTarget").transform;
            scene.Splines.Add(CreateSpline(Uneven()));
            scene.Splines.Add(CreateSpline(Ring(9, 7f), true));
            scene.Splines.Add(CreateSpline(Ring(6, 4f), true, SplineType.Bezier));
            scene.Splines[1].SampleMode = SampleMode.Uniform;
            var stub = CreateSpline(new[] { new ControlPoint(scene.Splines[0].GetPointPosition(4)), new ControlPoint(new float3(0f, 9f, 0f)) }, false, SplineType.Linear);
            var node = Create("Node").AddComponent<SplineNode>();
            node.Type = NodeType.Free;
            node.transform.position = scene.Splines[0].GetPointPosition(4);
            node.AddConnection(scene.Splines[0], 4);
            node.AddConnection(stub, 0);
            var ringStub = CreateSpline(new[] { new ControlPoint(scene.Splines[1].GetPointPosition(0)), new ControlPoint(new float3(0f, 9f, 0f)) }, false, SplineType.Linear);
            var ringNode = Create("RingNode").AddComponent<SplineNode>();
            ringNode.Type = NodeType.Free;
            ringNode.transform.position = scene.Splines[1].GetPointPosition(0);
            ringNode.AddConnection(scene.Splines[1], 0);
            ringNode.AddConnection(ringStub, 0);
            for (var s = 0; s < scene.Splines.Count; s++)
            {
                var group = scene.Splines[s].AddMarkerGroup("Main");
                var positions = new[] { 0.0, 0.13, 0.5, 0.77, 0.99 };
                for (var t = 0; t < positions.Length; t++)
                {
                    var trigger = group.AddTrigger(positions[t], (TriggerType)(t % 3));
                    trigger.WorkOnce = t == 3;
                    var label = $"trigger{s}.{t}";
                    trigger.AddListener((SplineConsumer user) => Log(scene, user, label));
                }
            }
            for (var i = 0; i < 18; i++)
            {
                var spline = scene.Splines[i % 3];
                SplineTracker tracer;
                if (i % 6 == 5)
                {
                    var positioner = Create("Positioner").AddComponent<SplineAnchor>();
                    positioner.Spline = spline;
                    positioner.Mode = i % 4 == 1 ? PositionMode.Distance : PositionMode.Percent;
                    positioner.UseTriggers = true;
                    if (i == 5)
                    {
                        positioner.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.2, 0.8, 0.25f, 0.75f), new float2(0.4f, 0.9f)) };
                        positioner.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.0, 0.5), new float3(15f, 40f, -20f)) };
                    }
                    tracer = positioner;
                }
                else
                {
                    var follower = Create("Follower").AddComponent<SplineMover>();
                    follower.Spline = spline;
                    follower.Speed = 2f + i * 1.7f;
                    follower.Wrap = (FollowWrap)(i % 3);
                    follower.Direction = i % 4 == 3 ? Direction.Backward : Direction.Forward;
                    follower.StartPosition = (i * 0.137) % 1.0;
                    follower.UseTriggers = i % 2 == 0;
                    if (i == 4) follower.SetClipRange(0.7, 0.3);
                    if (i == 7) follower.SetClipRange(0.2, 0.8);
                    if (i == 8)
                    {
                        follower.FollowMode = FollowMode.Time;
                        follower.Duration = 1.3f;
                    }
                    if (i == 10) follower.SpeedModifier.Keys = new[] { new SpeedKey(new ModifierRegion(0.2, 0.6, 0.3f, 0.7f), 3f, SpeedModifierMode.Multiply) };
                    if (i == 11)
                    {
                        follower.Motion.Offset = new float2(0.5f, 1f);
                        follower.Motion.RotationOffset = new float3(0f, 0f, 30f);
                        follower.Motion.ApplyScale = new bool3(true, false, true);
                    }
                    if (i == 13)
                    {
                        follower.Motion.RetainLocalPosition = true;
                        follower.Motion.ApplyScale = new bool3(true);
                        follower.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.3, 0.9), 0.8f) };
                    }
                    if (i == 3) follower.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.1, 0.7, 0.2f, 0.8f), new float2(0.6f, -0.3f)) };
                    if (i == 9) follower.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.0, 1.0, 0.1f, 0.9f), scene.LookTarget) };
                    if (i == 14)
                    {
                        follower.ColorModifier.Keys = new[] { new ColorKey(new ModifierRegion(0.1, 0.6), Color.red, ColorModifierMode.Multiply) };
                        follower.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.6, 0.2), new float3(0f, 25f, 10f)) };
                    }
                    follower.OnEndReached += f => Log(scene, f, "end");
                    follower.OnBeginningReached += f => Log(scene, f, "beginning");
                    tracer = follower;
                }
                tracer.ForceComponentPath = !batched;
                tracer.transform.position = new float3(i, 0f, 0f);
                tracer.OnNode += (t, junctions) =>
                {
                    for (var k = 0; k < junctions.Count; k++) Log(scene, t, $"node{junctions[k].PointIndex}");
                };
                scene.Tracers.Add(tracer);
                scene.Logs.Add(tracer, new List<string>());
            }
            return scene;
        }

        static void Log(Scene scene, SplineConsumer user, string entry)
        {
            if (user is SplineTracker tracer && scene.Logs.TryGetValue(tracer, out var log)) log.Add($"{scene.Frame}:{entry}");
        }

        static void Advance(Scene scene, int frame)
        {
            scene.Frame = frame;
            scene.LookTarget.position = new float3(math.sin(frame * 0.05f) * 10f, 5f, math.cos(frame * 0.05f) * 10f);
            if (frame == 150) scene.Tracers[3].OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(-1f, 0.5f)), new OffsetKey(new ModifierRegion(0.4, 0.6), new float2(0.2f, 0.2f)) };
            if (frame == 170) scene.Tracers[3].OffsetModifier.Blend = 0.5f;
            if (frame == 180) scene.Tracers[0].SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.0, 1.0), 2f) };
            if (frame == 190) scene.Tracers[0].Motion.ApplyScale = new bool3(true);
            if (frame == 220) scene.Tracers[14].ColorModifier.Keys = System.Array.Empty<ColorKey>();
            if (frame >= 100 && frame < 150) scene.Splines[0].SetPointPosition(3, new float3(5f, math.sin(frame * 0.2f) * 3f, 1f));
            if (frame == 200)
            {
                ((SplineMover)scene.Tracers[1]).Speed = 21f;
                scene.Tracers[2].Direction = Direction.Backward;
            }
            for (var i = 0; i < scene.Tracers.Count; i++)
            {
                if (scene.Tracers[i] is SplineAnchor positioner) positioner.Position = positioner.Mode == PositionMode.Percent ? (frame * 0.011 + i * 0.1) % 1.0 : (frame * 0.3) % 25.0;
            }
        }

        [Test]
        public void BatchedAndPerComponentPathsAgree()
        {
            var batched = Build(true);
            var single = Build(false);
            for (var frame = 0; frame < 300; frame++)
            {
                Advance(batched, frame);
                Advance(single, frame);
                Step();
                for (var i = 0; i < batched.Tracers.Count; i++)
                {
                    var a = batched.Tracers[i];
                    var b = single.Tracers[i];
                    if (frame == 1)
                    {
                        Assert.That(a.IsBatched, Is.True, $"tracer {i}");
                        Assert.That(b.IsBatched, Is.False, $"tracer {i}");
                    }
                    Assert.That(math.distance((float3)a.transform.position, (float3)b.transform.position), Is.LessThan(1e-4f), $"frame {frame} tracer {i}");
                    Assert.That(math.abs(math.dot(((quaternion)a.transform.rotation).value, ((quaternion)b.transform.rotation).value)), Is.GreaterThan(1f - 1e-6f), $"frame {frame} tracer {i}");
                    Assert.That(math.distance((float3)a.transform.localScale, (float3)b.transform.localScale), Is.LessThan(1e-4f));
                    Assert.That(a.Distance, Is.EqualTo(b.Distance).Within(1e-6), $"frame {frame} tracer {i}");
                    Assert.That(a.Result.Percent, Is.EqualTo(b.Result.Percent).Within(1e-7), $"frame {frame} tracer {i}");
                    var modifiedA = a.ModifiedResult;
                    var modifiedB = b.ModifiedResult;
                    Assert.That(math.distance(modifiedA.Position, modifiedB.Position), Is.LessThan(1e-4f), $"frame {frame} tracer {i}");
                    Assert.That(modifiedA.Size, Is.EqualTo(modifiedB.Size).Within(1e-5f), $"frame {frame} tracer {i}");
                    Assert.That(((Vector4)modifiedA.Color - (Vector4)modifiedB.Color).magnitude, Is.LessThan(1e-5f), $"frame {frame} tracer {i}");
                }
            }
            var events = 0;
            for (var i = 0; i < batched.Tracers.Count; i++)
            {
                Assert.That(batched.Logs[batched.Tracers[i]], Is.EqualTo(single.Logs[single.Tracers[i]]), $"tracer {i}");
                events += batched.Logs[batched.Tracers[i]].Count;
            }
            Debug.Log($"[accuracy] tracer-batch-equivalence events {events} over 300 frames, 18 tracers");
            Assert.That(events, Is.GreaterThan(100));
        }

        [UnityTest]
        public IEnumerator ThousandFollowersDoNotAllocate()
        {
            var crossings = 0;
            var nodes = 0;
            var ends = 0;
            var splines = new SplineContainer[10];
            for (var s = 0; s < splines.Length; s++)
            {
                splines[s] = CreateSpline(Ring(8, 5f + s), true);
                var group = splines[s].AddMarkerGroup("Main");
                for (var t = 0; t < 10; t++) group.AddTrigger(t * 0.1 + 0.05, TriggerType.Both).AddListener((SplineConsumer _) => crossings++);
                var stub = CreateSpline(new[] { new ControlPoint(splines[s].GetPointPosition(2)), new ControlPoint(new float3(0f, 20f, 0f)) }, false, SplineType.Linear);
                var node = Create("Node").AddComponent<SplineNode>();
                node.Type = NodeType.Free;
                node.transform.position = splines[s].GetPointPosition(2);
                node.AddConnection(splines[s], 2);
                node.AddConnection(stub, 0);
            }
            System.Action<SplineTracker, List<SplineJunction>> onNode = (_, junctions) => nodes += junctions.Count;
            System.Action<SplineMover> onEnd = _ => ends++;
            var followers = new SplineMover[1000];
            for (var i = 0; i < followers.Length; i++)
            {
                var follower = CreateFollower(splines[i % splines.Length], 3f + i % 17, i % 5 == 0 ? FollowWrap.PingPong : FollowWrap.Loop);
                follower.StartPosition = (i * 0.0137) % 1.0;
                follower.UseTriggers = true;
                follower.OnNode += onNode;
                follower.OnEndReached += onEnd;
                follower.ForceComponentPath = i % 10 == 0;
                followers[i] = follower;
            }
            var probe = Create("Probe").AddComponent<PhaseProbe>();
            var window = new FrameAllocationWindow();
            probe.OnUpdate = () =>
            {
                window.Begin();
                SplineSystem.Step(UpdateMode.Update);
                _ = followers[7].Result;
                window.End();
            };
            for (var i = 0; i < 90; i++) yield return null;
            using var recorder = new ProfilerRecorder(ProfilerCategory.Memory, "GC.Alloc", 128, ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            var crossingsBefore = crossings;
            var nodesBefore = nodes;
            var endsBefore = ends;
            recorder.Start();
            yield return window.Measure();
            recorder.Stop();
            probe.OnUpdate = null;
            var batchedCount = 0;
            for (var i = 0; i < followers.Length; i++)
            {
                if (followers[i].IsBatched) batchedCount++;
            }
            Debug.Log($"[perf] playmode-tracer-frame-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames, {crossings - crossingsBefore} trigger crossings, {nodes - nodesBefore} nodes, {ends - endsBefore} ends, {batchedCount} batched");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(batchedCount, Is.EqualTo(900));
            Assert.That(crossings - crossingsBefore, Is.GreaterThan(0));
            Assert.That(nodes - nodesBefore, Is.GreaterThan(0));
            Assert.That(ends - endsBefore, Is.GreaterThan(0));
            window.AssertNoAllocation();
        }
    }
}
