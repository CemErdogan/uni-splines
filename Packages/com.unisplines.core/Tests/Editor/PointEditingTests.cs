using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class PointEditingTests
    {
        static bool BitEqual<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where T : unmanaged
        {
            return MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));
        }

        static NativeSpline Create(ControlPoint[] points, SplineType type, bool closed, SampleMode mode, FrameMode frames, bool transformed)
        {
            var spline = new NativeSpline(Allocator.Persistent) { Type = type, Closed = closed, SampleMode = mode, FrameMode = frames };
            if (transformed) spline.SetTransform(TestSplines.Matrix(0));
            spline.SetPoints(points);
            spline.Rebuild();
            return spline;
        }

        static void AssertSame(NativeSpline actual, NativeSpline expected, string context)
        {
            Assert.That(BitEqual(actual.Points, expected.Points), Is.True, $"points {context}");
            Assert.That(BitEqual(actual.Segments, expected.Segments), Is.True, $"segments {context}");
            Assert.That(BitEqual(actual.Attributes, expected.Attributes), Is.True, $"attributes {context}");
            Assert.That(BitEqual(actual.Arcs, expected.Arcs), Is.True, $"arcs {context}");
            Assert.That(BitEqual(actual.SegmentDistances, expected.SegmentDistances), Is.True, $"distances {context}");
            Assert.That(BitEqual(actual.SegmentSampleStarts, expected.SegmentSampleStarts), Is.True, $"starts {context}");
            Assert.That(BitEqual(actual.BakedSamples, expected.BakedSamples), Is.True, $"samples {context}");
            Assert.That(BitEqual(actual.SampleUps, expected.SampleUps), Is.True, $"ups {context}");
            Assert.That(BitEqual(actual.SampleColors, expected.SampleColors), Is.True, $"colors {context}");
            Assert.That(BitEqual(actual.SampleParameters, expected.SampleParameters), Is.True, $"parameters {context}");
            for (var i = 0; i <= 40; i++)
            {
                var t = i / 40.0;
                var a = actual.Evaluate(t);
                var b = expected.Evaluate(t);
                Assert.That(a.Position, Is.EqualTo(b.Position), $"position {context} t={t}");
                Assert.That(a.Up, Is.EqualTo(b.Up), $"up {context} t={t}");
                Assert.That(actual.GetPercent(t * expected.Length), Is.EqualTo(expected.GetPercent(t * expected.Length)), $"percent {context} t={t}");
            }
        }

        [Test]
        public void InsertMatchesSetPoints([Values] SplineType type, [Values(false, true)] bool closed, [Values(0, 1, 4, 8, 9)] int index,
            [Values(SampleMode.Parametric, SampleMode.Adaptive, SampleMode.Uniform)] SampleMode mode)
        {
            var points = new List<ControlPoint>(TestSplines.RandomPoints(41, 9));
            using var owner = Create(points.ToArray(), type, closed, mode, FrameMode.Interpolated, false);
            var spline = owner;
            var inserted = TestSplines.RandomPoints(42, 1)[0];
            spline.InsertPoint(index, inserted);
            Assert.That(spline.Rebuild(), Is.True);
            points.Insert(index, inserted);
            using var expected = Create(points.ToArray(), type, closed, mode, FrameMode.Interpolated, false);
            AssertSame(spline, expected, $"insert {index}");
        }

        [Test]
        public void RemoveMatchesSetPoints([Values] SplineType type, [Values(false, true)] bool closed, [Values(0, 1, 4, 7, 8)] int index,
            [Values(SampleMode.Parametric, SampleMode.Adaptive, SampleMode.Uniform)] SampleMode mode)
        {
            var points = new List<ControlPoint>(TestSplines.RandomPoints(43, 9));
            using var owner = Create(points.ToArray(), type, closed, mode, FrameMode.Interpolated, false);
            var spline = owner;
            spline.RemovePoint(index);
            Assert.That(spline.Rebuild(), Is.True);
            points.RemoveAt(index);
            using var expected = Create(points.ToArray(), type, closed, mode, FrameMode.Interpolated, false);
            AssertSame(spline, expected, $"remove {index}");
        }

        [Test]
        public void TrailPatternMatchesSetPoints([Values(SplineType.CatmullRom, SplineType.Bezier)] SplineType type, [Values] FrameMode frames, [Values(false, true)] bool transformed)
        {
            var source = TestSplines.RandomPoints(44, 40);
            var points = new List<ControlPoint>();
            for (var i = 0; i < 12; i++) points.Add(source[i]);
            using var owner = Create(points.ToArray(), type, false, SampleMode.Adaptive, frames, transformed);
            var spline = owner;
            for (var step = 12; step < source.Length; step++)
            {
                spline.InsertPoint(spline.PointCount, source[step]);
                spline.RemovePoint(0);
                if (step % 3 == 0) spline.SetPoint(5, source[step - 5]);
                spline.Rebuild();
                points.Add(source[step]);
                points.RemoveAt(0);
                if (step % 3 == 0) points[5] = source[step - 5];
                using var expected = Create(points.ToArray(), type, false, SampleMode.Adaptive, frames, transformed);
                AssertSame(spline, expected, $"step {step}");
            }
        }

        [Test]
        public void InsertPointFromOwnBufferCopiesTheSourcePoint([Values(6, 8)] int count, [Values(false, true)] bool closed)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i, i * i, -i));
            using var owner = Create(points, SplineType.CatmullRom, closed, SampleMode.Parametric, FrameMode.Interpolated, false);
            var spline = owner;
            spline.InsertPoint(1, spline.Points[4]);
            Assert.That(spline.PointCount, Is.EqualTo(count + 1));
            Assert.That(spline.Points[1], Is.EqualTo(points[4]));
            Assert.That(spline.Points[5], Is.EqualTo(points[4]));
        }

        [Test]
        public void SetPointFromOwnBufferCopiesTheSourcePoint()
        {
            var points = new ControlPoint[8];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i, i * i, -i));
            using var owner = Create(points, SplineType.CatmullRom, false, SampleMode.Parametric, FrameMode.Interpolated, false);
            var spline = owner;
            spline.SetPoint(1, spline.Points[4]);
            Assert.That(spline.Points[1], Is.EqualTo(points[4]));
            Assert.That(spline.Points[4], Is.EqualTo(points[4]));
        }

        [Test]
        public void InsertIntoFullListKeepsDistancesIncreasing([Values(8, 16)] int count)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i, math.sin(i), 0f));
            using var owner = Create(points, SplineType.CatmullRom, false, SampleMode.Parametric, FrameMode.Interpolated, false);
            var spline = owner;
            spline.InsertPoint(count / 2, new ControlPoint(new float3(count / 2 - 0.5f, 2f, 0f)));
            spline.Rebuild();
            var distances = spline.SegmentDistances;
            Assert.That(distances.Length, Is.EqualTo(count + 1));
            for (var i = 1; i < distances.Length; i++) Assert.That(distances[i], Is.GreaterThan(distances[i - 1]), $"distance {i}");
            Assert.That((float)distances[distances.Length - 1], Is.EqualTo(spline.Length));
        }

        [Test]
        public void EditsBeforeRebuildAreKept()
        {
            var points = new List<ControlPoint>(TestSplines.RandomPoints(45, 10));
            using var owner = Create(points.ToArray(), SplineType.CatmullRom, true, SampleMode.Parametric, FrameMode.Interpolated, false);
            var spline = owner;
            var extra = TestSplines.RandomPoints(46, 3);
            spline.SetPoint(7, extra[0]);
            spline.InsertPoint(3, extra[1]);
            spline.SetPoint(1, extra[2]);
            spline.RemovePoint(9);
            spline.Rebuild();
            points[7] = extra[0];
            points.Insert(3, extra[1]);
            points[1] = extra[2];
            points.RemoveAt(9);
            using var expected = Create(points.ToArray(), SplineType.CatmullRom, true, SampleMode.Parametric, FrameMode.Interpolated, false);
            AssertSame(spline, expected, "mixed");
        }

        [Test]
        public void SmallSplinesGrowAndShrink([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var source = TestSplines.RandomPoints(47, 6);
            var points = new List<ControlPoint>();
            using var owner = Create(points.ToArray(), type, closed, SampleMode.Parametric, FrameMode.Interpolated, false);
            var spline = owner;
            for (var i = 0; i < source.Length; i++)
            {
                spline.InsertPoint(i / 2, source[i]);
                points.Insert(i / 2, source[i]);
                spline.Rebuild();
                using var expected = Create(points.ToArray(), type, closed, SampleMode.Parametric, FrameMode.Interpolated, false);
                AssertSame(spline, expected, $"grow {i}");
            }
            while (points.Count > 0)
            {
                spline.RemovePoint(1 % points.Count);
                points.RemoveAt(1 % points.Count);
                spline.Rebuild();
                using var expected = Create(points.ToArray(), type, closed, SampleMode.Parametric, FrameMode.Interpolated, false);
                AssertSame(spline, expected, $"shrink {points.Count}");
            }
        }

        [Test]
        public void OutOfRangeIndicesDoNotThrow()
        {
            var points = TestSplines.RandomPoints(48, 5);
            using var owner = Create(points, SplineType.Bezier, false, SampleMode.Parametric, FrameMode.Interpolated, true);
            var spline = owner;
            var version = spline.Version;
            spline.SetPoint(-1, points[0]);
            spline.SetPoint(5, points[0]);
            spline.SetPointWorld(-3, points[0]);
            spline.SetPointWorld(99, points[0]);
            spline.RemovePoint(-1);
            spline.RemovePoint(5);
            Assert.That(spline.Rebuild(), Is.False);
            Assert.That(spline.Version, Is.EqualTo(version));
            Assert.That(spline.GetPointWorld(-4).Position, Is.EqualTo(spline.GetPointWorld(0).Position));
            Assert.That(spline.GetPointWorld(77).Position, Is.EqualTo(spline.GetPointWorld(4).Position));
            spline.GetSample(-1, out var first);
            spline.GetSample(0, out var expectedFirst);
            spline.GetSample(spline.SampleCount + 3, out var last);
            spline.GetSample(spline.SampleCount - 1, out var expectedLast);
            Assert.That(first.Position, Is.EqualTo(expectedFirst.Position));
            Assert.That(last.Position, Is.EqualTo(expectedLast.Position));
            spline.InsertPoint(-5, points[1]);
            spline.InsertPoint(50, points[2]);
            spline.Rebuild();
            Assert.That(spline.PointCount, Is.EqualTo(7));
            Assert.That(spline.Points[0].Position, Is.EqualTo(points[1].Position));
            Assert.That(spline.Points[6].Position, Is.EqualTo(points[2].Position));
        }

        [Test]
        public void EmptySplineAccessorsDoNotThrow()
        {
            using var owner = new NativeSpline(Allocator.Persistent);
            var spline = owner;
            spline.SetPoint(0, new ControlPoint(new float3(1f)));
            Assert.That(spline.GetPointWorld(3).Position, Is.EqualTo(float3.zero));
            spline.GetSample(2, out var sample);
            Assert.That(TestSplines.IsFinite(sample), Is.True);
            spline.RemovePoint(0);
            Assert.That(spline.PointCount, Is.EqualTo(0));
        }

        [Test]
        public void CachedPositionMatchesCachedSample([Values] SampleMode mode, [Values(false, true)] bool closed)
        {
            using var spline = Create(TestSplines.RandomPoints(49, 8), SplineType.CatmullRom, closed, mode, FrameMode.Interpolated, true);
            var t = new double[301];
            for (var i = 0; i < t.Length; i++) t[i] = i / 300.0 * 1.2 - 0.1;
            var positions = new float3[t.Length];
            spline.EvaluateCachedPositions(t, positions);
            for (var i = 0; i < t.Length; i++)
            {
                var expected = spline.EvaluateCached(t[i]).Position;
                Assert.That(spline.EvaluateCachedPosition(t[i]), Is.EqualTo(expected), $"t={t[i]}");
                Assert.That(positions[i], Is.EqualTo(expected), $"batch t={t[i]}");
            }
        }

        [Test]
        public void CachedPositionWithoutSamplesIsExact()
        {
            using var owner = Create(TestSplines.RandomPoints(50, 6), SplineType.Bezier, false, SampleMode.Parametric, FrameMode.Interpolated, false);
            var spline = owner;
            spline.BakeSamples = false;
            spline.Rebuild();
            for (var i = 0; i <= 20; i++) Assert.That(spline.EvaluateCachedPosition(i / 20.0), Is.EqualTo(spline.EvaluatePosition(i / 20.0)));
        }
    }
}
