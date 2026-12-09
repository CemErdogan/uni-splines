using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class FrameTests
    {
        const float Tolerance = 1e-4f;

        static void AssertOrthonormal(in CurveSample sample, string context)
        {
            Assert.That(TestSplines.IsFinite(sample), Is.True, context);
            Assert.That(math.length(sample.Forward), Is.EqualTo(1f).Within(Tolerance), context);
            Assert.That(math.length(sample.Up), Is.EqualTo(1f).Within(Tolerance), context);
            Assert.That(math.dot(sample.Forward, sample.Up), Is.EqualTo(0f).Within(Tolerance), context);
            Assert.That(math.length(sample.Right), Is.EqualTo(1f).Within(Tolerance), context);
        }

        static void AssertAllFinite(NativeSpline spline, string context)
        {
            for (var i = 0; i <= 64; i++)
            {
                var t = i / 64.0;
                AssertOrthonormal(spline.Evaluate(t), $"{context} t={t}");
                Assert.That(math.all(math.isfinite(spline.EvaluatePosition(t))), Is.True, context);
            }
            for (var i = -1; i <= spline.PointCount; i++) AssertOrthonormal(spline.EvaluateAtPoint(i), $"{context} point={i}");
        }

        [Test]
        public void FrameIsOrthonormalEverywhere([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(21, 9);
            using var spline = TestSplines.Create(points, type, closed);
            AssertAllFinite(spline, $"{type} closed={closed}");
        }

        [Test]
        public void RotationMatchesBasis([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(22, 6);
            using var spline = TestSplines.Create(points, type, false);
            for (var i = 0; i <= 20; i++)
            {
                var sample = spline.Evaluate(i / 20.0);
                var rotation = sample.Rotation;
                Assert.That(math.distance(math.mul(rotation, new float3(0f, 0f, 1f)), sample.Forward), Is.LessThan(Tolerance));
                Assert.That(math.distance(math.mul(rotation, new float3(0f, 1f, 0f)), sample.Up), Is.LessThan(Tolerance));
                Assert.That(math.distance(math.mul(rotation, new float3(1f, 0f, 0f)), sample.Right), Is.LessThan(Tolerance));
            }
        }

        [Test]
        public void FallbackUpIsOrthonormalInEveryDirection()
        {
            var random = new Random(23);
            using var owner = new NativeSpline(Allocator.Persistent);
            var spline = owner;
            spline.Type = SplineType.Linear;
            var points = new ControlPoint[2];
            for (var i = 0; i < 2000; i++)
            {
                var direction = i == 0 ? new float3(0f, 0f, -1f) : i == 1 ? new float3(0f, 0f, 1f) : random.NextFloat3Direction();
                points[0] = new ControlPoint(float3.zero) { Normal = float3.zero };
                points[1] = new ControlPoint(direction) { Normal = float3.zero };
                spline.SetPoints(points);
                spline.Rebuild();
                var sample = spline.Evaluate(0.5);
                Assert.That(math.distance(sample.Forward, direction), Is.LessThan(Tolerance));
                AssertOrthonormal(sample, $"direction={direction}");
            }
        }

        [Test]
        public void DuplicatePointsGiveFiniteFrames([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)),
                new ControlPoint(new float3(0f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(2f, 1f, 0f))
            };
            using var spline = TestSplines.Create(points, type, closed);
            AssertAllFinite(spline, $"{type} closed={closed}");
        }

        [Test]
        public void AllPointsCoincidentGivesFiniteFrames([Values] SplineType type, [Values(0f, 0.5f, 1f)] float alpha)
        {
            var points = new[] { new ControlPoint(new float3(3f)), new ControlPoint(new float3(3f)), new ControlPoint(new float3(3f)) };
            using var spline = TestSplines.Create(points, type, false, alpha);
            AssertAllFinite(spline, $"{type}");
        }

        [Test]
        public void NormalParallelToTangentFallsBack([Values] SplineType type)
        {
            var points = new ControlPoint[4];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(0f, 0f, i)) { Normal = new float3(0f, 0f, 1f), TangentIn = new float3(0f, 0f, -0.3f), TangentOut = new float3(0f, 0f, 0.3f) };
            using var spline = TestSplines.Create(points, type, false);
            AssertAllFinite(spline, $"{type}");
        }

        [Test]
        public void ZeroNormalFallsBack()
        {
            var points = TestSplines.RandomPoints(24, 4);
            for (var i = 0; i < points.Length; i++) points[i].Normal = float3.zero;
            using var spline = TestSplines.Create(points, SplineType.CatmullRom, false);
            AssertAllFinite(spline, "zero normal");
        }

        [Test]
        public void FewPointsGiveFiniteResults([Values(0, 1, 2)] int count, [Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(25, count);
            using var spline = TestSplines.Create(points, type, closed);
            Assert.That(spline.SegmentCount, Is.EqualTo(count < 2 ? 0 : closed ? count : count - 1));
            AssertAllFinite(spline, $"{count} points");
            if (count == 1) Assert.That(spline.EvaluatePosition(0.7), Is.EqualTo(points[0].Position));
            if (count == 0) Assert.That(spline.EvaluatePosition(0.7), Is.EqualTo(float3.zero));
            var positions = new float3[3];
            var samples = new CurveSample[3];
            spline.EvaluatePositions(new[] { 0.0, 0.5, 1.0 }, positions);
            spline.Evaluate(new[] { 0.0, 0.5, 1.0 }, samples);
            for (var i = 0; i < 3; i++) AssertOrthonormal(samples[i], "batch");
        }

        [Test]
        public void BatchMatchesSingle([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(26, 8);
            using var spline = TestSplines.Create(points, type, closed);
            var t = new double[257];
            for (var i = 0; i < t.Length; i++) t[i] = i / 256.0 * 1.2 - 0.1;
            var positions = new float3[t.Length];
            var samples = new CurveSample[t.Length];
            spline.EvaluatePositions(t, positions);
            spline.Evaluate(t, samples);
            for (var i = 0; i < t.Length; i++)
            {
                var single = spline.Evaluate(t[i]);
                Assert.That(positions[i], Is.EqualTo(spline.EvaluatePosition(t[i])));
                Assert.That(samples[i].Position, Is.EqualTo(single.Position));
                Assert.That(samples[i].Up, Is.EqualTo(single.Up));
                Assert.That(samples[i].Percent, Is.EqualTo(single.Percent));
            }
        }

        [Test]
        public void ForwardAtStationaryEndsFollowsCurve([Values(1f, 100f)] float spacing, [Values(false, true)] bool closed)
        {
            var points = new ControlPoint[4];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * spacing, (i % 2) * spacing * 0.5f, 0f));
            using var spline = TestSplines.Create(points, SplineType.Bezier, closed);
            for (var i = 0; i < spline.SegmentCount; i++)
            {
                var start = points[i].Position;
                var end = points[(i + 1) % points.Length].Position;
                var chord = math.normalize(end - start);
                var tStart = i / (double)spline.SegmentCount;
                var tEnd = (i + 1) / (double)spline.SegmentCount;
                var atStart = i == 0 ? spline.Evaluate(tStart).Forward : spline.EvaluateAtPoint(i).Forward;
                Assert.That(math.dot(atStart, chord), Is.GreaterThan(0.999f), $"start {i}");
                var atEnd = closed || i < spline.SegmentCount - 1 ? spline.Evaluate(tEnd - 1e-9).Forward : spline.Evaluate(tEnd).Forward;
                Assert.That(math.dot(atEnd, chord), Is.GreaterThan(0.999f), $"end {i}");
                Assert.That(math.dot(atEnd, spline.Evaluate(tEnd - 1e-3).Forward), Is.GreaterThan(0.99f), $"end continuity {i}");
            }
        }

        [Test]
        public void LinearForwardFollowsSegment()
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(1f, 1f, 0f)) };
            using var spline = TestSplines.Create(points, SplineType.Linear, false);
            Assert.That(math.distance(spline.Evaluate(0.1).Forward, new float3(1f, 0f, 0f)), Is.LessThan(Tolerance));
            Assert.That(math.distance(spline.Evaluate(0.9).Forward, new float3(0f, 1f, 0f)), Is.LessThan(Tolerance));
        }

        [Test]
        public void LinearAverageDirectionBlendsCorners()
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(1f, 1f, 0f)) };
            using var owner = TestSplines.Create(points, SplineType.Linear, false);
            var spline = owner;
            spline.LinearAverageDirection = true;
            spline.Rebuild();
            var corner = math.normalize(new float3(1f, 1f, 0f));
            Assert.That(math.distance(spline.EvaluateAtPoint(0).Forward, new float3(1f, 0f, 0f)), Is.LessThan(Tolerance));
            Assert.That(math.distance(spline.EvaluateAtPoint(1).Forward, corner), Is.LessThan(Tolerance));
            Assert.That(math.distance(spline.EvaluateAtPoint(2).Forward, new float3(0f, 1f, 0f)), Is.LessThan(Tolerance));
            Assert.That(math.distance(spline.Evaluate(0.25).Forward, math.normalize(new float3(1f, 0f, 0f) + corner)), Is.LessThan(Tolerance));
            Assert.That(math.distance(spline.EvaluatePosition(0.25), new float3(0.5f, 0f, 0f)), Is.LessThan(Tolerance));
        }

        [Test]
        public void Is2DIsPlanar([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(27, 6);
            using var owner = TestSplines.Create(points, type, closed);
            var spline = owner;
            spline.Is2D = true;
            spline.Rebuild();
            for (var i = 0; i <= 50; i++)
            {
                var sample = spline.Evaluate(i / 50.0);
                Assert.That(sample.Position.z, Is.EqualTo(0f));
                Assert.That(sample.Forward.z, Is.EqualTo(0f).Within(Tolerance));
                Assert.That(sample.Up, Is.EqualTo(new float3(0f, 0f, -1f)));
                AssertOrthonormal(sample, "2D");
            }
        }

        [Test]
        public void ValueEaseRemapsSizeAndColour()
        {
            var start = new ControlPoint(new float3(0f)) { Size = 0f, Color = UnityEngine.Color.black };
            var end = new ControlPoint(new float3(1f, 0f, 0f)) { Size = 1f, Color = UnityEngine.Color.white };
            using var spline = TestSplines.Create(new[] { start, end }, SplineType.Linear, false);
            Assert.That(spline.Evaluate(0.5).Size, Is.EqualTo(0.5f).Within(1e-6f));
            var squares = new float[33];
            for (var i = 0; i < squares.Length; i++) squares[i] = (i / 32f) * (i / 32f);
            spline.SetValueEase(squares);
            Assert.That(spline.Rebuild(), Is.True);
            Assert.That(spline.Evaluate(0.5).Size, Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(spline.Evaluate(0.5).Color.g, Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(spline.Evaluate(1.0).Size, Is.EqualTo(1f).Within(1e-6f));
            spline.SetValueEase(System.ReadOnlySpan<float>.Empty);
            Assert.That(spline.Evaluate(0.25).Size, Is.EqualTo(0.25f).Within(1e-6f));
        }

        [Test]
        public void IdenticalEaseTableDoesNotRebuild()
        {
            var points = new[] { new ControlPoint(new float3(0f)), new ControlPoint(new float3(1f, 0f, 0f)) };
            using var spline = TestSplines.Create(points, SplineType.Linear, false);
            var table = new[] { 0f, 0.3f, 1f };
            spline.SetValueEase(table);
            spline.SetNormalEase(table);
            Assert.That(spline.Rebuild(), Is.True);
            spline.SetValueEase((float[])table.Clone());
            spline.SetNormalEase(table);
            Assert.That(spline.Rebuild(), Is.False);
            table[1] = 0.4f;
            spline.SetValueEase(table);
            Assert.That(spline.Rebuild(), Is.True);
            spline.SetNormalEase(System.ReadOnlySpan<float>.Empty);
            Assert.That(spline.Rebuild(), Is.True);
            spline.SetNormalEase(System.ReadOnlySpan<float>.Empty);
            Assert.That(spline.Rebuild(), Is.False);
        }

        [Test]
        public void NormalEaseRemapsNormalBlend()
        {
            var start = new ControlPoint(new float3(0f)) { Normal = new float3(0f, 1f, 0f) };
            var end = new ControlPoint(new float3(1f, 0f, 0f)) { Normal = new float3(0f, 0f, 1f) };
            using var spline = TestSplines.Create(new[] { start, end }, SplineType.Linear, false);
            Assert.That(math.distance(spline.Evaluate(0.5).Up, math.normalize(new float3(0f, 1f, 1f))), Is.LessThan(Tolerance));
            spline.SetNormalEase(new[] { 0f, 0f });
            Assert.That(math.distance(spline.Evaluate(0.5).Up, new float3(0f, 1f, 0f)), Is.LessThan(Tolerance));
            Assert.That(spline.Evaluate(0.5).Size, Is.EqualTo(1f));
        }
    }
}
