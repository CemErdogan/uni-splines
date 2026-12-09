using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineUserApiTests
    {
        const int RangeCount = 29;
        const float PositionTolerance = 1e-4f;
        const double PercentTolerance = 1e-9;

        static readonly double[][] Ranges =
        {
            new[] { 0.0, 1.0 },
            new[] { 0.15, 0.6 },
            new[] { 0.85, 0.2 },
            new[] { -0.4, 1.3 }
        };

        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        static ClipRange ClipOf(int kind)
        {
            return kind == 0 ? ClipRange.Full : kind == 1 ? new ClipRange(0.2, 0.65) : new ClipRange(0.8, 0.35);
        }

        SplineConsumerProbe CreateUser(SplineContainer spline, in ClipRange clip)
        {
            var user = _scene.Create("User").AddComponent<SplineConsumerProbe>();
            user.Spline = spline;
            user.Clip = clip;
            user.RebuildImmediate();
            return user;
        }

        static double Parameter(double from, double to, int index, int count)
        {
            return math.lerp(from, to, count > 1 ? index / (double)(count - 1) : 0.0);
        }

        static void AssertSame(in CurveSample expected, in CurveSample actual, string context)
        {
            Assert.That(math.distance(expected.Position, actual.Position), Is.LessThan(PositionTolerance), context);
            Assert.That(math.distance(expected.Forward, actual.Forward), Is.LessThan(1e-3f), context);
            Assert.That(math.distance(expected.Up, actual.Up), Is.LessThan(1e-3f), context);
            Assert.That(actual.Percent, Is.EqualTo(expected.Percent).Within(PercentTolerance), context);
        }

        [Test]
        public void ClipRangeFillMatchesSingleCalls([Values] EvaluateMode mode, [Values(0, 1, 2)] int clipKind, [Values] bool closed)
        {
            var user = CreateUser(_scene.Wave(9, closed), ClipOf(clipKind));
            var samples = new NativeArray<CurveSample>(RangeCount, Allocator.Temp);
            var positions = new float3[RangeCount];
            for (var r = 0; r < Ranges.Length; r++)
            {
                var from = Ranges[r][0];
                var to = Ranges[r][1];
                user.Evaluate(samples, from, to, mode);
                user.EvaluatePositions(positions, from, to, mode);
                for (var i = 0; i < RangeCount; i++)
                {
                    var t = Parameter(from, to, i, RangeCount);
                    var context = $"clip={clipKind} range={from}..{to} i={i}";
                    Assert.That(samples[i].Percent, Is.EqualTo(math.clamp(t, 0.0, 1.0)).Within(PercentTolerance), context);
                    AssertSame(user.Evaluate(samples[i].Percent, mode), samples[i], context);
                    Assert.That(math.distance(user.EvaluatePosition(t, mode), positions[i]), Is.LessThan(PositionTolerance), context);
                }
            }
            samples.Dispose();
        }

        [Test]
        public void BatchPositionsMatchSingleCalls([Values(0, 1, 2)] int clipKind)
        {
            var user = CreateUser(_scene.Wave(9, true), ClipOf(clipKind));
            var percents = new[] { -0.2, 0.0, 0.1, 0.33, 0.5, 0.77, 0.99, 1.0, 1.5 };
            var positions = new float3[percents.Length];
            user.EvaluatePositions(percents, positions);
            for (var i = 0; i < percents.Length; i++) Assert.That(math.distance(user.EvaluatePosition(percents[i]), positions[i]), Is.LessThan(PositionTolerance), $"percent={percents[i]}");
            var nativePercents = new NativeArray<double>(percents, Allocator.Temp);
            var nativePositions = new NativeArray<float3>(percents.Length, Allocator.Temp);
            user.EvaluatePositions(nativePercents, nativePositions);
            for (var i = 0; i < percents.Length; i++) Assert.That(math.distance(positions[i], nativePositions[i]), Is.LessThan(PositionTolerance));
            nativePercents.Dispose();
            nativePositions.Dispose();
        }

        [Test]
        public void EvaluateAtPointReturnsAClipSpacePercent([Values(0, 1, 2)] int clipKind)
        {
            var spline = _scene.Wave(9, true);
            var user = CreateUser(spline, ClipOf(clipKind));
            for (var i = -1; i <= spline.PointCount; i++)
            {
                var global = spline.EvaluateAtPoint(i);
                var local = user.EvaluateAtPoint(i);
                Assert.That(math.distance(global.Position, local.Position), Is.LessThan(PositionTolerance));
                Assert.That(local.Percent, Is.EqualTo(user.ClipPercent(global.Percent)).Within(PercentTolerance));
            }
        }

        [Test]
        public void UniformFillIsEvenlySpacedInsideTheClip([Values(0, 1, 2)] int clipKind, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode sampleMode)
        {
            var spline = _scene.Wave(9, true);
            spline.SampleMode = sampleMode;
            var user = CreateUser(spline, ClipOf(clipKind));
            var total = user.CalculateLength();
            var samples = new CurveSample[RangeCount];
            for (var r = 0; r < 3; r++)
            {
                var from = Ranges[r][0];
                var to = Ranges[r][1];
                user.EvaluateUniform(from, to, samples);
                var start = user.CalculateLength(0.0, from);
                var end = user.CalculateLength(0.0, to);
                for (var i = 0; i < RangeCount; i++)
                {
                    var context = $"clip={clipKind} range={from}..{to} i={i}";
                    Assert.That(samples[i].Percent, Is.InRange(0.0, 1.0), context);
                    var expected = math.lerp(start, end, i / (float)(RangeCount - 1));
                    Assert.That(user.CalculateLength(0.0, samples[i].Percent), Is.EqualTo(expected).Within(1e-3f * total), context);
                    Assert.That(math.distance(user.EvaluatePosition(samples[i].Percent), samples[i].Position), Is.LessThan(2e-3f), context);
                }
            }
        }

        [Test]
        public void RangedProjectionStaysInsideTheRange([Values] EvaluateMode mode, [Values(0, 1, 2)] int clipKind)
        {
            var user = CreateUser(_scene.Wave(9, true), ClipOf(clipKind));
            var tolerance = mode == EvaluateMode.Exact ? 1e-3f : 5e-2f;
            var queries = new[] { new float3(3f, 4f, 0f), new float3(9f, -1f, 2f), new float3(14f, 0f, -3f) };
            for (var q = 0; q < queries.Length; q++)
            {
                var query = queries[q];
                for (var r = 0; r < 3; r++)
                {
                    var low = math.min(Ranges[r][0], Ranges[r][1]);
                    var high = math.max(Ranges[r][0], Ranges[r][1]);
                    var sample = user.Project(query, Ranges[r][0], Ranges[r][1], mode);
                    user.Project(query, out var other, Ranges[r][0], Ranges[r][1], mode);
                    var context = $"query={q} range={low}..{high}";
                    Assert.That(sample.Percent, Is.InRange(low - 1e-6, high + 1e-6), context);
                    Assert.That(other.Percent, Is.EqualTo(sample.Percent), context);
                    var best = float.MaxValue;
                    for (var k = 0; k <= 2000; k++) best = math.min(best, math.distance(query, user.EvaluatePosition(math.lerp(low, high, k / 2000.0))));
                    Assert.That(math.distance(query, sample.Position), Is.LessThan(best + tolerance), context);
                }
                var full = user.Project(query, 0.0, 1.0, mode);
                var reference = user.Project(query, mode);
                Assert.That(math.distance(full.Position, reference.Position), Is.LessThan(1e-4f));
                Assert.That(full.Percent, Is.EqualTo(reference.Percent).Within(1e-6));
            }
        }

        SplineContainer Square()
        {
            var spline = _scene.Create("Square").AddComponent<SplineContainer>();
            spline.Type = SplineType.Linear;
            spline.Closed = true;
            spline.SampleMode = SampleMode.Uniform;
            spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 10f)), new ControlPoint(new float3(0f, 0f, 10f)) }, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        GameObject Cube(float3 position)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _scene.Track(cube);
            cube.transform.position = position;
            return cube;
        }

        [Test]
        public void RaycastIsLimitedToTheClipRange()
        {
            var spline = Square();
            var inside = Cube(new float3(2f, 0f, 0f));
            var outside = Cube(new float3(10f, 0f, 5f));
            Physics.SyncTransforms();
            var user = CreateUser(spline, new ClipRange(0.875, 0.125));
            Assert.That(spline.Raycast(out var containerHit, out _, ~0, 1.0, 0.2, 0.6), Is.True);
            Assert.That(containerHit.collider.gameObject, Is.SameAs(outside));
            Assert.That(user.Raycast(out var hit, out var percent, ~0), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(inside));
            Assert.That(percent, Is.InRange(0.0, 1.0));
            Assert.That(math.distance(user.EvaluatePosition(percent), new float3(1.5f, 0f, 0f)), Is.LessThan(0.05f));
            Assert.That(user.Raycast(out _, out _, ~0, 1.0, 0.0, 0.4), Is.False);
            var hits = new RaycastHit[8];
            var percents = new double[8];
            var found = user.RaycastAll(hits, percents, ~0);
            Assert.That(found, Is.GreaterThan(0));
            for (var i = 0; i < found; i++)
            {
                Assert.That(hits[i].collider.gameObject, Is.SameAs(inside));
                Assert.That(percents[i], Is.InRange(0.6, 1.0));
            }
            Assert.That(user.RaycastAll(new System.Span<RaycastHit>(hits), new System.Span<double>(percents), ~0, 1.0, 0.0, 0.4), Is.EqualTo(0));
            user.Clip = new ClipRange(0.25, 0.5);
            Assert.That(user.Raycast(out hit, out percent, ~0), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(outside));
            Assert.That(math.distance(user.EvaluatePosition(percent), new float3(10f, 0f, 4.5f)), Is.LessThan(0.05f));
        }

        [Test]
        public void ClipQueriesDoNotAllocate([Values] EvaluateMode mode)
        {
            var spline = Square();
            Cube(new float3(2f, 0f, 0f));
            Physics.SyncTransforms();
            var user = CreateUser(spline, new ClipRange(0.875, 0.125));
            var samples = new NativeArray<CurveSample>(64, Allocator.Temp);
            var positions = new NativeArray<float3>(64, Allocator.Temp);
            var percents = new NativeArray<double>(64, Allocator.Temp);
            for (var i = 0; i < percents.Length; i++) percents[i] = i / 63.0;
            var hits = new RaycastHit[4];
            var hitPercents = new double[4];
            var query = new float3(3f, 1f, 1f);
            ControllerTestScene.AssertNoAllocation(() => user.Evaluate(samples, 0.1, 0.9, mode));
            ControllerTestScene.AssertNoAllocation(() => user.Evaluate(samples.AsSpan(), mode: mode));
            ControllerTestScene.AssertNoAllocation(() => user.EvaluatePositions(positions, 0.2, 0.7, mode));
            ControllerTestScene.AssertNoAllocation(() => user.EvaluatePositions(positions.AsSpan()));
            ControllerTestScene.AssertNoAllocation(() => user.EvaluatePositions(percents, positions));
            ControllerTestScene.AssertNoAllocation(() => user.EvaluatePositions(percents.AsReadOnlySpan(), positions.AsSpan()));
            ControllerTestScene.AssertNoAllocation(() => user.EvaluateUniform(0.0, 1.0, samples));
            ControllerTestScene.AssertNoAllocation(() => user.EvaluateAtPoint(2));
            ControllerTestScene.AssertNoAllocation(() => user.Project(query, 0.1, 0.8, mode));
            ControllerTestScene.AssertNoAllocation(() => user.Project(query, out _, 0.1, 0.8, mode));
            ControllerTestScene.AssertNoAllocation(() => user.Raycast(out _, out _, ~0));
            ControllerTestScene.AssertNoAllocation(() => user.RaycastAll(hits, hitPercents, ~0));
            samples.Dispose();
            positions.Dispose();
            percents.Dispose();
        }

        [Test]
        public void NodeConnectionsFillAList()
        {
            var first = _scene.Wave(5);
            var second = _scene.Wave(5);
            var node = _scene.Create("Node").AddComponent<SplineNode>();
            node.transform.position = (Vector3)first.GetPointPosition(2);
            node.AddConnection(first, 2);
            node.AddConnection(second, 4, true);
            var results = new List<SplineNode.Connection>(8) { default, default, default };
            node.GetConnections(results);
            Assert.That(results.Count, Is.EqualTo(2));
            for (var i = 0; i < results.Count; i++)
            {
                var expected = node.GetConnection(i);
                Assert.That(results[i].Spline, Is.SameAs(expected.Spline));
                Assert.That(results[i].PointIndex, Is.EqualTo(expected.PointIndex));
                Assert.That(results[i].InvertTangents, Is.EqualTo(expected.InvertTangents));
            }
            node.GetConnections(null);
            ControllerTestScene.AssertNoAllocation(() => node.GetConnections(results));
        }

        [Test]
        public void EditingOneModifierKeyRebuildsTheOwner()
        {
            var user = CreateUser(_scene.Wave(6), ClipRange.Full);
            SplineSystem.Step(UpdateMode.Update);
            var builds = user.Builds;
            var index = user.SizeModifier.AddKey(new SizeKey(new ModifierRegion(0.0, 1.0), 2f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(user.Builds, Is.EqualTo(builds + 1));
            user.GetSample(3, out var sample);
            Assert.That(sample.Size, Is.EqualTo(3f).Within(1e-4f));
            user.SizeModifier.SetKey(index, new SizeKey(new ModifierRegion(0.0, 1.0), 4f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(user.Builds, Is.EqualTo(builds + 2));
            user.GetSample(3, out sample);
            Assert.That(sample.Size, Is.EqualTo(5f).Within(1e-4f));
            user.SizeModifier.AddKey(new SizeKey(new ModifierRegion(0.0, 1.0), 1f));
            user.SizeModifier.RemoveKey(index);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(user.Builds, Is.EqualTo(builds + 3));
            user.GetSample(3, out sample);
            Assert.That(sample.Size, Is.EqualTo(2f).Within(1e-4f));
            var toggle = 0;
            ControllerTestScene.AssertNoAllocation(() =>
            {
                toggle ^= 1;
                user.SizeModifier.SetKey(0, new SizeKey(new ModifierRegion(0.0, 1.0), toggle));
                SplineSystem.Step(UpdateMode.Update);
            });
        }

        [Test]
        public void EditingOneMeshScaleKeyRebuildsTheMesh()
        {
            var spline = _scene.Wave(6);
            var tube = _scene.Create("Tube").AddComponent<SplineTube>();
            tube.Spline = spline;
            tube.RebuildImmediate();
            SplineSystem.Step(UpdateMode.Update);
            var generated = tube.GenerateCount;
            tube.MeshScaleRegion.AddKey(new MeshScaleKey(new ModifierRegion(0.4, 0.6), new float3(2f, 3f, 1f)));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(tube.GenerateCount, Is.EqualTo(generated + 1));
            tube.MeshScaleRegion.SetKey(0, new MeshScaleKey(new ModifierRegion(0.4, 0.6), new float3(1f, 1f, 1f)));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(tube.GenerateCount, Is.EqualTo(generated + 2));
        }

        [Test]
        public void ChangedRuleRebuildsEveryPlacementThatUsesIt()
        {
            var spline = _scene.Line(10f);
            var sine = _scene.Track(ScriptableObject.CreateInstance<SineRule>());
            sine.Amplitude = 1f;
            sine.Frequency = 0.25f;
            var instances = _scene.Create("Instances").AddComponent<SplineInstances>();
            instances.Count = 5;
            instances.OffsetRule = sine;
            instances.Spline = spline;
            var bystander = _scene.Create("Bystander").AddComponent<SplineInstances>();
            bystander.Count = 5;
            bystander.Spline = spline;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.GetPose(4).Position.y, Is.EqualTo(1f).Within(1e-4f));
            var builds = instances.BuildCount;
            var bystanderBuilds = bystander.BuildCount;
            sine.Amplitude = 3f;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.BuildCount, Is.EqualTo(builds + 1));
            Assert.That(bystander.BuildCount, Is.EqualTo(bystanderBuilds));
            Assert.That(instances.GetPose(4).Position.y, Is.EqualTo(3f).Within(1e-4f));
            sine.Amplitude = 3f;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.BuildCount, Is.EqualTo(builds + 1));
            instances.enabled = false;
            sine.Amplitude = 2f;
            instances.enabled = true;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.GetPose(4).Position.y, Is.EqualTo(2f).Within(1e-4f));
        }
    }
}
