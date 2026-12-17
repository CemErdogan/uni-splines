using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineContainerPolylineTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineContainer CreateSpline(int count, SplineSpace space = SplineSpace.World)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.Space = space;
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i, math.sin(i * 0.5f), 0f));
            spline.SetPoints(points);
            spline.RebuildImmediate();
            return spline;
        }

        static PolylineFit Fit(float spacing, float tolerance = 0f)
        {
            return new PolylineFit
            {
                Spacing = spacing,
                SmoothPasses = 2,
                Smoothing = 0.5f,
                PinnedEnds = 1,
                Tolerance = tolerance,
                StartUp = new float3(0f, 1f, 0f)
            };
        }

        static float3[] Rope(int count, float phase)
        {
            var rope = new float3[count];
            for (var i = 0; i < count; i++)
            {
                var x = i * 0.25f + 0.02f * math.sin(i * 1.7f);
                rope[i] = new float3(x, math.sin(x * 0.6f + phase) * 1.5f, math.cos(x * 0.4f + phase) * 0.5f);
            }
            return rope;
        }

        static PolylineState State(SplineContainer spline)
        {
            var field = typeof(SplineContainer).GetField("_polyline", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (PolylineState)field.GetValue(spline);
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void SetPolylineAllocatesNothingAfterWarmUp([Values(0f, 0.001f)] float tolerance)
        {
            var spline = CreateSpline(8);
            var first = Rope(40, 0f);
            var second = Rope(40, 0.3f);
            var fit = Fit(0.25f, tolerance);
            var flip = false;
            NUnit.Framework.TestDelegate call = () =>
            {
                spline.SetPolyline(flip ? first : second, fit);
                flip = !flip;
                spline.RebuildImmediate();
            };
            NUnit.Framework.TestDelegate skipped = () => spline.SetPolyline(first, fit);
            call();
            call();
            NoAllocation.Assert(call);
            skipped();
            NoAllocation.Assert(skipped);
        }

        [Test]
        public void BehavesLikeSetPoints()
        {
            var fitted = CreateSpline(10);
            var copied = CreateSpline(10);
            var nodes = new SplineNode[2];
            for (var i = 0; i < nodes.Length; i++)
            {
                nodes[i] = Create("Node").AddComponent<SplineNode>();
                nodes[i].AddConnection(i == 0 ? fitted : copied, 7);
            }
            var fittedVersion = fitted.Version;
            var copiedVersion = copied.Version;

            Assert.That(fitted.SetPolyline(Rope(9, 0f), Fit(0.6f)), Is.True);
            copied.SetPoints(fitted.GetPointsArray());

            Assert.That(fitted.PointCount, Is.LessThan(8));
            Assert.That(copied.PointCount, Is.EqualTo(fitted.PointCount));
            Assert.That(nodes[0].ConnectionCount, Is.EqualTo(nodes[1].ConnectionCount));
            Assert.That(nodes[0].ConnectionCount, Is.EqualTo(0));
            Assert.That(fitted.IsDirty, Is.EqualTo(copied.IsDirty));
            Assert.That(fitted.Version, Is.EqualTo(fittedVersion));
            fitted.RebuildImmediate();
            copied.RebuildImmediate();
            Assert.That(fitted.Version - fittedVersion, Is.EqualTo(copied.Version - copiedVersion));
            Assert.That(fitted.Version, Is.GreaterThan(fittedVersion));
            for (var k = 0; k <= 10; k++) AssertClose(copied.EvaluatePosition(k / 10.0), fitted.EvaluatePosition(k / 10.0), 1e-6f);
        }

        [Test]
        public void QueriesSeeNewPointsInTheSameFrame([Values] bool polyline)
        {
            var spline = CreateSpline(12);
            var reference = CreateSpline(3);
            var rope = Rope(30, 1f);
            if (polyline)
            {
                spline.SetPolyline(rope, Fit(0.3f));
                reference.SetPoints(spline.GetPointsArray());
            }
            else
            {
                var points = new ControlPoint[rope.Length];
                for (var i = 0; i < rope.Length; i++) points[i] = new ControlPoint(rope[i]);
                spline.SetPoints(points);
                reference.SetPoints(points);
            }
            Assert.That(spline.IsDirty, Is.True);
            var distance = 2.75;
            var position = spline.EvaluatePositionAtDistance(distance);
            spline.EvaluateAtDistance(distance, out var sample);
            reference.RebuildImmediate();
            reference.EvaluateAtDistance(distance, out var expected);
            AssertClose(expected.Position, position, 1e-5f);
            AssertClose(expected.Position, sample.Position, 1e-5f);
            AssertClose(expected.Up, sample.Up, 1e-5f);
            Assert.That(spline.Length, Is.EqualTo(reference.Length).Within(1e-5f));
        }

        [Test]
        public void ToleranceKeepsVersion()
        {
            var spline = CreateSpline(4);
            var rope = Rope(30, 0f);
            var fit = Fit(0.3f, 0.01f);
            Assert.That(spline.SetPolyline(rope, fit), Is.True);
            spline.RebuildImmediate();
            var version = spline.Version;
            for (var i = 0; i < rope.Length; i++) rope[i].y += 0.008f;
            Assert.That(spline.SetPolyline(rope, fit), Is.False);
            Assert.That(spline.IsDirty, Is.False);
            spline.RebuildImmediate();
            Assert.That(spline.Version, Is.EqualTo(version));
            rope[12].y += 0.05f;
            Assert.That(spline.SetPolyline(rope, fit), Is.True);
            Assert.That(spline.IsDirty, Is.True);
            spline.RebuildImmediate();
            Assert.That(spline.Version, Is.GreaterThan(version));
        }

        [Test]
        public void OutsideEditDefeatsTolerance()
        {
            var spline = CreateSpline(4);
            var rope = Rope(20, 0f);
            var fit = Fit(0.4f, 0.01f);
            spline.SetPolyline(rope, fit);
            var expected = spline.GetPointPosition(3);
            spline.SetPointPosition(3, expected + new float3(0f, 2f, 0f));
            Assert.That(spline.SetPolyline(rope, fit), Is.True);
            AssertClose(expected, spline.GetPointPosition(3), 1e-6f);
        }

        [Test]
        public void WorkingMemoryIsLazyAndDiesWithTheContainer()
        {
            var spline = CreateSpline(4);
            Assert.That(State(spline).IsCreated, Is.False);
            spline.SetPolyline(Rope(10, 0f), Fit(0.3f));
            Assert.That(State(spline).IsCreated, Is.True);
            Assert.That(State(spline).Seeded, Is.EqualTo(1));
            spline.enabled = false;
            Assert.That(State(spline).IsCreated, Is.False);
            spline.enabled = true;
            Assert.That(State(spline).IsCreated, Is.False);
        }

        [Test]
        public void DisabledContainerStoresFittedPoints()
        {
            var disabled = CreateSpline(4, SplineSpace.Local);
            var enabled = CreateSpline(4, SplineSpace.Local);
            disabled.transform.position = new Vector3(1f, 2f, 3f);
            enabled.transform.position = new Vector3(1f, 2f, 3f);
            var rope = Rope(20, 0.7f);
            disabled.enabled = false;
            Assert.That(disabled.SetPolyline(rope, Fit(0.3f)), Is.True);
            Assert.That(State(disabled).IsCreated, Is.False);
            disabled.enabled = true;
            enabled.SetPolyline(rope, Fit(0.3f));
            Assert.That(disabled.PointCount, Is.EqualTo(enabled.PointCount));
            for (var i = 0; i < enabled.PointCount; i++)
            {
                AssertClose(enabled.GetPointPosition(i), disabled.GetPointPosition(i), 1e-5f);
                AssertClose(enabled.GetPointNormal(i), disabled.GetPointNormal(i), 1e-5f);
            }
        }

        [Test]
        public void ConvertsWorldInputIntoLocalSpline()
        {
            var spline = CreateSpline(4, SplineSpace.Local);
            spline.transform.SetPositionAndRotation(new Vector3(3f, -2f, 1f), Quaternion.Euler(10f, 70f, -20f));
            spline.transform.localScale = new Vector3(2f, 2f, 2f);
            var rope = Rope(25, 0.5f);
            spline.SetPolyline(rope, Fit(0.3f));
            AssertClose(rope[0], spline.GetPointPosition(0), 1e-4f);
            AssertClose(rope[rope.Length - 1], spline.GetPointPosition(spline.PointCount - 1), 1e-4f);
            var local = spline.GetPoint(0, SplineSpace.Local);
            Assert.That(math.length(local.Normal), Is.EqualTo(1f).Within(1e-4f));
            var world = spline.GetPoint(1, SplineSpace.World);
            var forward = math.normalize(spline.GetPointPosition(2) - spline.GetPointPosition(0));
            Assert.That(math.abs(math.dot(forward, world.Normal)), Is.LessThan(1e-3f));
        }

        static float3 Wave(float x)
        {
            return new float3(x, math.sin(x * 0.5f) * 2f, 0f);
        }

        static float3[] BunchedWave()
        {
            var input = new List<float3>();
            for (var i = 0; i < 40; i++) input.Add(Wave(i * 0.1f));
            for (var i = 0; i <= 20; i++) input.Add(Wave(4f + i * 0.8f));
            return input.ToArray();
        }

        static float PolylineDistance(float3 point, float3[] polyline)
        {
            var best = float.MaxValue;
            for (var i = 1; i < polyline.Length; i++)
            {
                var a = polyline[i - 1];
                var ab = polyline[i] - a;
                var t = math.saturate(math.dot(point - a, ab) / math.max(math.dot(ab, ab), 1e-12f));
                best = math.min(best, math.distance(point, a + ab * t));
            }
            return best;
        }

        static string Measure(SplineContainer spline, float3[] polyline)
        {
            spline.RebuildImmediate();
            var samples = spline.Native.BakedSamples;
            var shortest = float.MaxValue;
            var longest = 0f;
            for (var i = 1; i < samples.Length; i++)
            {
                var gap = math.distance(samples[i - 1].Position, samples[i].Position);
                shortest = math.min(shortest, gap);
                longest = math.max(longest, gap);
            }
            var positions = new float3[4000];
            spline.EvaluatePositions(positions);
            var deviation = 0f;
            for (var i = 0; i < positions.Length; i++) deviation = math.max(deviation, PolylineDistance(positions[i], polyline));
            return $"points {spline.PointCount} samples {samples.Length} gap max {longest:F4} min {shortest:F4} ratio {longest / math.max(shortest, 1e-9f):F2} deviation {deviation:F4}";
        }

        SplineContainer Raw(float3[] input, SampleMode mode)
        {
            var spline = CreateSpline(2);
            spline.SampleMode = mode;
            var points = new ControlPoint[input.Length];
            for (var i = 0; i < input.Length; i++) points[i] = new ControlPoint(input[i]);
            spline.SetPoints(points);
            return spline;
        }

        [Test]
        public void ResamplingVersusUniformSampling()
        {
            var input = BunchedWave();
            var length = 0f;
            for (var i = 1; i < input.Length; i++) length += math.distance(input[i - 1], input[i]);
            var spacing = length / (input.Length - 1);
            var resampled = CreateSpline(2);
            var fit = Fit(spacing);
            fit.SmoothPasses = 0;
            resampled.SetPolyline(input, fit);
            var smoothed = CreateSpline(2);
            smoothed.SetPolyline(input, Fit(spacing));
            var parametric = Measure(Raw(input, SampleMode.Parametric), input);
            var uniform = Measure(Raw(input, SampleMode.Uniform), input);
            var fitted = Measure(resampled, input);
            var fittedSmooth = Measure(smoothed, input);
            Debug.Log($"[accuracy] polyline-bunched-1:8 raw-parametric {parametric}");
            Debug.Log($"[accuracy] polyline-bunched-1:8 raw-uniform {uniform}");
            Debug.Log($"[accuracy] polyline-bunched-1:8 setpolyline-parametric {fitted}");
            Debug.Log($"[accuracy] polyline-bunched-1:8 setpolyline-smoothed-parametric {fittedSmooth}");
        }
    }
}
