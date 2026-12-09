using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class TransformTests
    {
        const int PointCount = 7;

        static bool BitEqual<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where T : unmanaged
        {
            return MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));
        }

        static NativeSpline CreateTransformed(ControlPoint[] points, SplineType type, bool closed, in float4x4 matrix)
        {
            var spline = TestSplines.Create(points, type, closed);
            spline.SetTransform(matrix);
            spline.Rebuild();
            return spline;
        }

        static float MeanScale(in float4x4 matrix)
        {
            return (math.length(matrix.c0.xyz) + math.length(matrix.c1.xyz) + math.length(matrix.c2.xyz)) / 3f;
        }

        [Test]
        public void WorldQueriesMatchTransformedReference([Values] SplineType type, [Values(false, true)] bool closed, [Values(0, 1, 2, 3)] int kind)
        {
            var matrix = TestSplines.Matrix(kind);
            var points = TestSplines.RandomPoints(101, PointCount);
            var world = TestSplines.TransformPoints(points, matrix);
            var tolerance = 2e-6f * TestSplines.Extent(world) + 1e-5f;
            using var spline = CreateTransformed(points, type, closed, matrix);
            var segmentCount = spline.SegmentCount;
            var referenceLength = 0.0;
            for (var segment = 0; segment < segmentCount; segment++)
            {
                referenceLength += ReferenceCurves.ArcLength(world, type, closed, 0.5, segment, 0.0, 1.0, 128);
                for (var step = 0; step <= 10; step++)
                {
                    var u = step / 10.0;
                    var t = (segment + u) / segmentCount;
                    var expected = ReferenceCurves.SegmentPosition(world, type, closed, 0.5, segment, u);
                    var actual = spline.EvaluatePosition(t);
                    Assert.That(math.distance(expected, TestSplines.ToDouble(actual)), Is.LessThan(tolerance), $"kind={kind} segment={segment} u={u}");
                    var sample = spline.Evaluate(t);
                    Assert.That(sample.Position, Is.EqualTo(actual));
                    Assert.That(math.dot(sample.Forward, sample.Up), Is.EqualTo(0f).Within(1e-4f));
                    Assert.That(math.length(sample.Up), Is.EqualTo(1f).Within(1e-4f));
                }
            }
            Assert.That(math.abs(spline.Length - referenceLength) / referenceLength, Is.LessThan(2e-6), $"kind={kind}");
            var half = spline.Travel(0.0, (float)(referenceLength * 0.5));
            Assert.That(spline.GetDistance(half), Is.EqualTo(referenceLength * 0.5).Within(2e-6 * referenceLength));
        }

        [Test]
        public void ForwardFollowsWorldCurve([Values] SplineType type, [Values(0, 1, 2, 3)] int kind)
        {
            using var spline = CreateTransformed(TestSplines.RandomPoints(102, PointCount), type, false, TestSplines.Matrix(kind));
            const double h = 1e-4;
            for (var i = 1; i < 60; i++)
            {
                if (i % 10 == 0) continue;
                var t = i / 60.0;
                var difference = spline.EvaluatePosition(t + h) - spline.EvaluatePosition(t - h);
                if (math.length(difference) < 1e-4f) continue;
                Assert.That(math.dot(spline.Evaluate(t).Forward, math.normalize(difference)), Is.GreaterThan(0.999f), $"t={t}");
            }
        }

        [Test]
        public void RigidFrameRotatesLocalFrame([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(103, PointCount);
            var rotation = quaternion.Euler(0.4f, -1.2f, 2.1f);
            var matrix = float4x4.TRS(new float3(7f, -3f, 1f), rotation, new float3(1f));
            using var local = TestSplines.Create(points, type, false);
            using var world = CreateTransformed(points, type, false, matrix);
            for (var i = 0; i <= 40; i++)
            {
                var a = local.Evaluate(i / 40.0);
                var b = world.Evaluate(i / 40.0);
                Assert.That(math.distance(math.mul(rotation, a.Forward), b.Forward), Is.LessThan(1e-4f));
                Assert.That(math.distance(math.mul(rotation, a.Up), b.Up), Is.LessThan(1e-4f));
                Assert.That(b.Size, Is.EqualTo(a.Size).Within(1e-5f));
            }
        }

        [Test]
        public void SizeScalesByMeanAxisScale([Values(0, 1, 2, 3)] int kind)
        {
            var points = TestSplines.RandomPoints(104, PointCount);
            var matrix = TestSplines.Matrix(kind);
            using var local = TestSplines.Create(points, SplineType.CatmullRom, false);
            using var world = CreateTransformed(points, SplineType.CatmullRom, false, matrix);
            var scale = MeanScale(matrix);
            for (var i = 0; i <= 20; i++) Assert.That(world.Evaluate(i / 20.0).Size, Is.EqualTo(local.Evaluate(i / 20.0).Size * scale).Within(1e-4f));
            Assert.That(world.GetPointWorld(3).Size, Is.EqualTo(points[3].Size * scale).Within(1e-5f));
        }

        [Test]
        public unsafe void RigidChangeKeepsArcTables([Values] SplineType type, [Values(false, true)] bool closed, [Values] SampleMode mode)
        {
            var points = TestSplines.RandomPoints(105, PointCount);
            var scale = new float3(0.5f, 2f, 3.5f);
            var before = float4x4.TRS(new float3(1f, 2f, 3f), quaternion.Euler(0.1f, 0.2f, 0.3f), scale);
            var after = float4x4.TRS(new float3(-5f, 4f, 0.5f), quaternion.Euler(1.4f, -0.6f, 2.2f), scale);
            using var owner = TestSplines.Create(points, type, closed);
            var spline = owner;
            spline.SampleMode = mode;
            spline.SetTransform(before);
            spline.Rebuild();
            fixed (SegmentArc* arcs = spline.Arcs)
            {
                for (var i = 0; i < spline.SegmentCount; i++) arcs[i].Padding = 4242;
            }
            var version = spline.Version;
            spline.SetTransform(after);
            Assert.That(spline.Rebuild(), Is.True);
            Assert.That(spline.Version, Is.EqualTo(version + 1));
            for (var i = 0; i < spline.SegmentCount; i++) Assert.That(spline.Arcs[i].Padding, Is.EqualTo(4242), "arc table was rebuilt");
            using var full = CreateTransformed(points, type, closed, after);
            var reference = full;
            reference.SampleMode = mode;
            reference.Rebuild();
            var tolerance = 1e-5f * TestSplines.Extent(TestSplines.TransformPoints(points, after));
            Assert.That(spline.Length, Is.EqualTo(reference.Length).Within(1e-6f * reference.Length));
            for (var i = 0; i <= 50; i++)
            {
                var a = spline.Evaluate(i / 50.0);
                var b = reference.Evaluate(i / 50.0);
                Assert.That(math.distance(a.Position, b.Position), Is.LessThan(tolerance));
                Assert.That(math.distance(a.Forward, b.Forward), Is.LessThan(1e-4f));
                Assert.That(math.distance(a.Up, b.Up), Is.LessThan(1e-4f));
            }
            Assert.That(spline.SampleCount, Is.EqualTo(reference.SampleCount));
            for (var i = 0; i < spline.SampleCount; i++)
            {
                Assert.That(math.distance(spline.BakedSamples[i].Position, reference.BakedSamples[i].Position), Is.LessThan(tolerance));
                Assert.That(math.distance(spline.SampleUps[i], reference.SampleUps[i]), Is.LessThan(1e-4f));
                Assert.That(spline.BakedSamples[i].Distance, Is.EqualTo(reference.BakedSamples[i].Distance).Within(1e-5f * reference.Length));
            }
        }

        [Test]
        public unsafe void ShapeChangeRebuildsArcTables()
        {
            using var owner = TestSplines.Create(TestSplines.RandomPoints(106, PointCount), SplineType.CatmullRom, false);
            var spline = owner;
            var length = spline.Length;
            fixed (SegmentArc* arcs = spline.Arcs) arcs[0].Padding = 4242;
            spline.SetTransform(float4x4.Scale(2f));
            spline.Rebuild();
            Assert.That(spline.Arcs[0].Padding, Is.EqualTo(0));
            Assert.That(spline.Length, Is.EqualTo(2f * length).Within(1e-5f * length));
        }

        [Test]
        public void ReturningToIdentityRestoresLocalResults([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(107, PointCount);
            using var reference = TestSplines.Create(points, type, true);
            using var owner = TestSplines.Create(points, type, true);
            var spline = owner;
            spline.SetTransform(float4x4.TRS(new float3(1f, 2f, 3f), quaternion.Euler(0.5f, 0.5f, 0.5f), new float3(1f)));
            spline.Rebuild();
            spline.SetTransform(float4x4.identity);
            spline.Rebuild();
            Assert.That(BitEqual(spline.Segments, reference.Segments), Is.True);
            Assert.That(BitEqual(spline.Attributes, reference.Attributes), Is.True);
            Assert.That(BitEqual(spline.BakedSamples, reference.BakedSamples), Is.True);
            Assert.That(BitEqual(spline.SampleUps, reference.SampleUps), Is.True);
        }

        [Test]
        public void SameTransformDoesNotDirty()
        {
            using var owner = TestSplines.Create(TestSplines.RandomPoints(108, PointCount), SplineType.CatmullRom, false);
            var spline = owner;
            spline.SetTransform(float4x4.identity);
            Assert.That(spline.Rebuild(), Is.False);
            spline.SetTransform(TestSplines.Matrix(1));
            Assert.That(spline.Rebuild(), Is.True);
            spline.SetTransform(TestSplines.Matrix(1));
            Assert.That(spline.Rebuild(), Is.False);
        }

        [Test]
        public void Is2DFlattensBeforeTransform([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(109, PointCount);
            var flat = new ControlPoint[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                flat[i] = points[i];
                flat[i].Position.z = 0f;
                flat[i].TangentIn.z = 0f;
                flat[i].TangentOut.z = 0f;
            }
            var matrix = TestSplines.Matrix(1);
            using var owner = TestSplines.Create(points, type, false);
            var spline = owner;
            spline.Is2D = true;
            spline.SetTransform(matrix);
            spline.Rebuild();
            using var expected = CreateTransformed(flat, type, false, matrix);
            var planeNormal = math.normalize(math.cross(matrix.c0.xyz, matrix.c1.xyz));
            for (var i = 0; i <= 40; i++)
            {
                var sample = spline.Evaluate(i / 40.0);
                Assert.That(math.distance(sample.Position, expected.EvaluatePosition(i / 40.0)), Is.LessThan(1e-4f));
                Assert.That(math.abs(math.dot(sample.Up, planeNormal)), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(math.dot(sample.Forward, sample.Up), Is.EqualTo(0f).Within(1e-4f));
            }
        }

        [Test]
        public void PointsStayLocalAndWorldPointsRoundTrip([Values(0, 1, 2, 3)] int kind)
        {
            var points = TestSplines.RandomPoints(110, PointCount);
            var matrix = TestSplines.Matrix(kind);
            using var owner = CreateTransformed(points, SplineType.CatmullRom, false, matrix);
            var spline = owner;
            Assert.That(spline.Points[2].Position, Is.EqualTo(points[2].Position));
            var world = spline.GetPointWorld(2);
            Assert.That(math.distance(TestSplines.ToDouble(world.Position), TestSplines.TransformPoint(matrix, points[2].Position)), Is.LessThan(1e-4));
            Assert.That(math.distance(TestSplines.ToDouble(world.TangentOut), TestSplines.TransformVector(matrix, points[2].TangentOut)), Is.LessThan(1e-4));
            Assert.That(math.distance(world.Position, spline.EvaluateAtPoint(2).Position), Is.LessThan(1e-4f));
            spline.SetPointWorld(2, world);
            var local = spline.Points[2];
            Assert.That(math.distance(local.Position, points[2].Position), Is.LessThan(1e-4f));
            Assert.That(math.distance(local.TangentIn, points[2].TangentIn), Is.LessThan(1e-4f));
            Assert.That(math.distance(math.normalize(local.Normal), math.normalize(points[2].Normal)), Is.LessThan(1e-4f));
            Assert.That(local.Size, Is.EqualTo(points[2].Size).Within(1e-5f));
            world.Position += new float3(1f, -2f, 0.5f);
            spline.SetPointWorld(2, world);
            spline.Rebuild();
            Assert.That(math.distance(spline.EvaluateAtPoint(2).Position, world.Position), Is.LessThan(1e-4f));
        }

        [Test]
        public void WorldNormalIsPerpendicularToTransformedPlane()
        {
            var point = new ControlPoint(float3.zero) { Normal = new float3(0f, 1f, 0f) };
            using var owner = TestSplines.Create(new[] { point, new ControlPoint(new float3(1f, 0f, 0f)) { Normal = new float3(0f, 1f, 0f) } }, SplineType.Linear, false);
            var spline = owner;
            var matrix = TestSplines.Matrix(2);
            spline.SetTransform(matrix);
            spline.Rebuild();
            var planeNormal = math.normalize(math.cross(matrix.c2.xyz, matrix.c0.xyz));
            Assert.That(math.dot(math.normalize(spline.GetPointWorld(0).Normal), planeNormal), Is.GreaterThan(0.9999f));
            Assert.That(math.dot(spline.Evaluate(0.5).Up, planeNormal), Is.GreaterThan(0.9999f));
        }

        [Test]
        public void WorldNormalsAreUnitAndRoundTrip([Values(1, 2, 3)] int kind)
        {
            var points = TestSplines.RandomPoints(112, PointCount);
            points[4].Normal = float3.zero;
            var matrix = TestSplines.Matrix(kind);
            using var owner = CreateTransformed(points, SplineType.CatmullRom, false, matrix);
            var spline = owner;
            var normalMatrix = math.transpose(math.inverse(new float3x3(matrix.c0.xyz, matrix.c1.xyz, matrix.c2.xyz)));
            for (var i = 0; i < PointCount; i++)
            {
                var world = spline.GetPointWorld(i);
                if (i == 4)
                {
                    Assert.That(world.Normal, Is.EqualTo(float3.zero));
                    continue;
                }
                Assert.That(math.length(world.Normal), Is.EqualTo(1f).Within(1e-5f), $"point {i}");
                var expected = math.normalize(math.mul(normalMatrix, points[i].Normal));
                Assert.That(math.dot(world.Normal, expected), Is.GreaterThan(1f - 1e-5f), $"point {i}");
                spline.SetPointWorld(i, world);
                Assert.That(math.distance(spline.Points[i].Normal, points[i].Normal), Is.LessThan(1e-5f), $"round trip {i}");
            }
            spline.SetPointWorld(4, spline.GetPointWorld(4));
            Assert.That(spline.Points[4].Normal, Is.EqualTo(float3.zero));
        }

        [Test]
        public void DegenerateScaleGivesFiniteResults([Values] SplineType type)
        {
            using var owner = TestSplines.Create(TestSplines.RandomPoints(111, PointCount), type, true);
            var spline = owner;
            spline.SetTransform(float4x4.TRS(new float3(1f), quaternion.Euler(0.3f, 0.2f, 0.1f), new float3(1f, 0f, 2f)));
            spline.Rebuild();
            for (var i = 0; i <= 20; i++) Assert.That(TestSplines.IsFinite(spline.Evaluate(i / 20.0)), Is.True);
            for (var i = 0; i < spline.SampleCount; i++) Assert.That(math.all(math.isfinite(spline.BakedSamples[i].PositionSize)), Is.True);
            spline.SetPointWorld(1, spline.GetPointWorld(1));
            Assert.That(math.all(math.isfinite(spline.Points[1].Position)), Is.True);
        }

        [Test]
        public void SinglePointIsTransformed()
        {
            var points = TestSplines.RandomPoints(112, 1);
            var matrix = TestSplines.Matrix(0);
            using var spline = CreateTransformed(points, SplineType.CatmullRom, false, matrix);
            Assert.That(math.distance(TestSplines.ToDouble(spline.EvaluatePosition(0.3)), TestSplines.TransformPoint(matrix, points[0].Position)), Is.LessThan(1e-4));
            Assert.That(spline.Evaluate(0.3).Size, Is.EqualTo(points[0].Size * 2.5f).Within(1e-5f));
        }
    }
}
