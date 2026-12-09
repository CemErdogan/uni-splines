using System;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplineOpsTests
    {
        const int ShapeSamples = 256;
        const int SegmentSteps = 16;
        const float ExactTolerance = 1e-5f;
        const float ShapeTolerance = 1e-4f;

        NativeList<ControlPoint> _output;
        NativeList<ControlPoint> _second;
        NativeSpline _spline;
        ControlPoint[] _points;
        ControlPoint[] _work;
        int[] _selection;

        [SetUp]
        public void SetUp()
        {
            _output = new NativeList<ControlPoint>(512, Allocator.Persistent);
            _second = new NativeList<ControlPoint>(512, Allocator.Persistent);
            _points = SmoothPoints(12);
            SplineOps.CatmullRomToBezier(_points, false, 0.5f);
            _work = (ControlPoint[])_points.Clone();
            _spline = Build(_points, SplineType.Bezier, false);
            _selection = new[] { 2, 3, 5, 7 };
        }

        [TearDown]
        public void TearDown()
        {
            _output.Dispose();
            _second.Dispose();
            _spline.Dispose();
        }

        static NativeSpline Build(ReadOnlySpan<ControlPoint> points, SplineType type, bool closed, float alpha = 0.5f)
        {
            var spline = new NativeSpline(Allocator.Persistent)
            {
                Type = type,
                Closed = closed,
                KnotParameterization = alpha
            };
            spline.SetPoints(points);
            spline.Rebuild();
            return spline;
        }

        static NativeSpline Build(NativeList<ControlPoint> points, SplineType type, bool closed, float alpha = 0.5f)
        {
            return Build(points.AsArray().AsReadOnlySpan(), type, closed, alpha);
        }

        static ControlPoint[] SmoothPoints(int count)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var t = 0.55f * i + 0.18f * math.sin(1.7f * i);
                points[i] = new ControlPoint(new float3(6f * math.cos(0.8f * t), 4f * math.sin(1.1f * t), 1.5f * t))
                {
                    Normal = new float3(0f, 1f, 0f),
                    Size = 1f + 0.1f * i,
                    Color = new Color(0.1f * i, 0.5f, 1f - 0.05f * i, 1f),
                    Mode = TangentMode.Mirrored
                };
            }
            return points;
        }

        static ControlPoint[] GentlePoints(int count)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var t = 0.25f * i + 0.08f * math.sin(1.7f * i);
                points[i] = new ControlPoint(new float3(6f * math.cos(0.5f * t), 4f * math.sin(0.6f * t), 1.5f * t)) { Mode = TangentMode.Mirrored };
            }
            return points;
        }

        static float3 SegmentPosition(NativeSpline spline, int segment, float u)
        {
            return spline.EvaluatePosition((segment + (double)u) / spline.SegmentCount);
        }

        static float Deviation(NativeSpline a, double aOffset, NativeSpline b, double bOffset, double direction, double length)
        {
            var max = 0f;
            for (var k = 0; k <= ShapeSamples; k++)
            {
                var s = length * k / ShapeSamples;
                var pa = a.EvaluatePosition(a.GetPercent(aOffset + s));
                var pb = b.EvaluatePosition(b.GetPercent(bOffset + direction * s));
                max = math.max(max, math.distance(pa, pb));
            }
            return max;
        }

        static float CurveDistance(NativeSpline from, NativeSpline to)
        {
            const int dense = 2048;
            var polyline = new float3[dense + 1];
            for (var i = 0; i <= dense; i++) polyline[i] = to.EvaluatePosition(i / (double)dense);
            var max = 0f;
            for (var k = 0; k <= ShapeSamples; k++)
            {
                var p = from.EvaluatePosition(k / (double)ShapeSamples);
                var best = float.MaxValue;
                for (var i = 0; i < dense; i++)
                {
                    var a = polyline[i];
                    var ab = polyline[i + 1] - a;
                    var t = math.saturate(math.dot(p - a, ab) / math.max(math.dot(ab, ab), 1e-20f));
                    best = math.min(best, math.distance(p, a + ab * t));
                }
                max = math.max(max, best);
            }
            return max;
        }

        static void AssertSegmentsMatch(NativeSpline actual, int actualFirst, NativeSpline expected, int expectedFirst, int count, bool reversed, float tolerance)
        {
            for (var k = 0; k < count; k++)
            {
                var expectedSegment = reversed ? expectedFirst - k : expectedFirst + k;
                expectedSegment = (expectedSegment % expected.SegmentCount + expected.SegmentCount) % expected.SegmentCount;
                for (var step = 0; step <= SegmentSteps; step++)
                {
                    var u = step / (float)SegmentSteps;
                    var a = SegmentPosition(actual, actualFirst + k, u);
                    var b = SegmentPosition(expected, expectedSegment, reversed ? 1f - u : u);
                    Assert.That(math.distance(a, b), Is.LessThan(tolerance), $"segment {actualFirst + k} u={u}");
                }
            }
        }

        [Test]
        public void ReverseKeepsShape([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(21, 7);
            var reversed = (ControlPoint[])points.Clone();
            SplineOps.Reverse(reversed);
            using var original = Build(points, type, closed);
            using var flipped = Build(reversed, type, closed);
            var tolerance = ExactTolerance * TestSplines.Extent(points);
            Assert.That(flipped.Length, Is.EqualTo(original.Length).Within(ShapeTolerance * original.Length));
            AssertSegmentsMatch(flipped, 0, original, closed ? points.Length - 2 : original.SegmentCount - 1, flipped.SegmentCount, true, tolerance);
            SplineOps.Reverse(reversed);
            for (var i = 0; i < points.Length; i++) Assert.That(reversed[i], Is.EqualTo(points[i]));
        }

        [Test]
        public void BreakKeepsShape([Values] SplineType type, [Values(0, 3)] int index)
        {
            var points = TestSplines.RandomPoints(22, 7);
            using var original = Build(points, type, true);
            SplineOps.Break(points, index, _output);
            Assert.That(_output.Length, Is.EqualTo(points.Length + 1));
            Assert.That(_output[0], Is.EqualTo(_output[_output.Length - 1]));
            using var broken = Build(_output, type, false);
            var tolerance = ExactTolerance * TestSplines.Extent(points);
            var exactEnds = type == SplineType.Bezier || type == SplineType.Linear;
            var first = exactEnds ? 0 : 1;
            var count = exactEnds ? broken.SegmentCount : broken.SegmentCount - 2;
            AssertSegmentsMatch(broken, first, original, index + first, count, false, tolerance);
            if (!exactEnds) Debug.Log($"[accuracy] ops-break-{type} end-segment deviation={CurveDistance(broken, original) / TestSplines.Extent(points):E2} of extent");
        }

        [Test]
        public void WeldClosingPointRestoresClosedSpline()
        {
            var points = TestSplines.RandomPoints(23, 6);
            using var original = Build(points, SplineType.Bezier, true);
            SplineOps.Break(points, 2, _output);
            Assert.That(SplineOps.WeldClosingPoint(_output, 1e-4f), Is.True);
            Assert.That(_output.Length, Is.EqualTo(points.Length));
            using var welded = Build(_output, SplineType.Bezier, true);
            AssertSegmentsMatch(welded, 0, original, 2, welded.SegmentCount, false, ExactTolerance * TestSplines.Extent(points));
            _output.Clear();
            for (var i = 0; i < points.Length; i++) _output.Add(points[i]);
            Assert.That(SplineOps.WeldClosingPoint(_output, 1e-4f), Is.False);
            Assert.That(_output.Length, Is.EqualTo(points.Length));
        }

        [Test]
        public void InsertLandsOnTheEvaluatedPosition([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(24, 6);
            points[2].TangentOut = float3.zero;
            points[3].TangentIn = float3.zero;
            using var original = Build(points, type, closed);
            var tolerance = ExactTolerance * TestSplines.Extent(points);
            for (var segment = 0; segment < original.SegmentCount; segment++)
            {
                var index = SplineOps.Insert(points, type, closed, 0.5f, segment, 0.3f, _output);
                Assert.That(index, Is.EqualTo(segment + 1));
                Assert.That(_output.Length, Is.EqualTo(points.Length + 1));
                Assert.That(math.distance(_output[index].Position, SegmentPosition(original, segment, 0.3f)), Is.LessThan(tolerance), $"segment {segment}");
                Assert.That(math.length(_output[index].Normal), Is.EqualTo(1f).Within(1e-5f));
            }
        }

        [Test]
        public void InsertKeepsExactShape([Values(SplineType.Bezier, SplineType.Linear)] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(25, 6);
            using var original = Build(points, type, closed);
            var tolerance = ShapeTolerance * TestSplines.Extent(points);
            var worst = 0f;
            for (var segment = 0; segment < original.SegmentCount; segment++)
            {
                SplineOps.Insert(points, type, closed, 0.5f, segment, 0.15f + 0.13f * segment, _output);
                using var inserted = Build(_output, type, closed);
                Assert.That(inserted.Length, Is.EqualTo(original.Length).Within(ShapeTolerance * original.Length));
                var deviation = Deviation(inserted, 0.0, original, 0.0, 1.0, original.Length);
                worst = math.max(worst, deviation);
                Assert.That(deviation, Is.LessThan(tolerance), $"segment {segment}");
            }
            Debug.Log($"[accuracy] ops-insert-{type}-{(closed ? "closed" : "open")} max={worst / TestSplines.Extent(points):E2} of extent");
        }

        [Test]
        public void BezierInsertRelaxesTangentModes()
        {
            var points = SmoothPoints(12);
            SplineOps.CatmullRomToBezier(points, false, 0f);
            SplineOps.Insert(points, SplineType.Bezier, false, 0.5f, 4, 0.3f, _output);
            for (var i = 4; i <= 6; i++)
            {
                var point = _output[i];
                Assert.That(point.Mode, Is.EqualTo(TangentMode.Free), $"point {i}");
                Assert.That(math.dot(math.normalize(point.TangentIn), math.normalize(point.TangentOut)), Is.LessThan(-0.9999f));
            }
            SplineOps.Insert(points, SplineType.Bezier, false, 0.5f, 4, 0.5f, _output);
            Assert.That(_output[5].Mode, Is.EqualTo(TangentMode.Mirrored));
            Assert.That(_output[3].Mode, Is.EqualTo(TangentMode.Mirrored));
        }

        [Test]
        public void ApproximatingInsertChangesShapeLittle([Values(SplineType.CatmullRom, SplineType.BSpline)] SplineType type)
        {
            var points = SmoothPoints(10);
            var extent = TestSplines.Extent(points);
            using var original = Build(points, type, false);
            SplineOps.Insert(points, type, false, 0.5f, 4, 0.5f, _output);
            using var inserted = Build(_output, type, false);
            var deviation = math.max(CurveDistance(inserted, original), CurveDistance(original, inserted)) / extent;
            Debug.Log($"[accuracy] ops-insert-{type} smooth-curve deviation={deviation:E2} of extent");
            Assert.That(deviation, Is.LessThan(type == SplineType.CatmullRom ? 3e-3f : 1e-2f));
        }

        [Test]
        public void SplitKeepsShape([Values(SplineType.Bezier, SplineType.Linear)] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(26, 6);
            using var original = Build(points, type, closed);
            var tolerance = ShapeTolerance * TestSplines.Extent(points);
            SplineOps.Split(points, type, closed, 0.5f, 2, 0.37f, _output, _second);
            var splitDistance = original.GetDistance(2.37 / original.SegmentCount);
            if (closed)
            {
                Assert.That(_second.Length, Is.EqualTo(0));
                Assert.That(_output.Length, Is.EqualTo(points.Length + 2));
                using var opened = Build(_output, type, false);
                Assert.That(opened.Length, Is.EqualTo(original.Length).Within(ShapeTolerance * original.Length));
                Assert.That(Deviation(opened, 0.0, original, splitDistance, 1.0, original.Length), Is.LessThan(tolerance));
                return;
            }
            Assert.That(_output.Length, Is.EqualTo(4));
            Assert.That(_second.Length, Is.EqualTo(points.Length - 2));
            using var first = Build(_output, type, false);
            using var second = Build(_second, type, false);
            Assert.That(first.Length + second.Length, Is.EqualTo(original.Length).Within(ShapeTolerance * original.Length));
            Assert.That(Deviation(first, 0.0, original, 0.0, 1.0, first.Length), Is.LessThan(tolerance));
            Assert.That(Deviation(second, 0.0, original, splitDistance, 1.0, second.Length), Is.LessThan(tolerance));
        }

        [Test]
        public void SplitAtPointDoesNotDuplicate()
        {
            SplineOps.Split(_points, SplineType.Bezier, false, 0.5f, 3, 0f, _output, _second);
            Assert.That(_output.Length, Is.EqualTo(4));
            Assert.That(_second.Length, Is.EqualTo(_points.Length - 3));
            Assert.That(_output[3], Is.EqualTo(_points[3]));
            Assert.That(_second[0], Is.EqualTo(_points[3]));
            SplineOps.Split(_points, SplineType.Bezier, false, 0.5f, 3, 1f, _output, _second);
            Assert.That(_output.Length, Is.EqualTo(5));
            Assert.That(_second[0], Is.EqualTo(_points[4]));
        }

        [Test]
        public void SplitThenMergeRestoresBezierShape([Values(false, true)] bool mergeFromSecond)
        {
            var points = TestSplines.RandomPoints(27, 7);
            using var original = Build(points, SplineType.Bezier, false);
            SplineOps.Split(points, SplineType.Bezier, false, 0.5f, 3, 0.6f, _output, _second);
            using var merged = new NativeList<ControlPoint>(16, Allocator.Persistent);
            if (mergeFromSecond) SplineOps.Merge(_second.AsArray().AsReadOnlySpan(), SplineOps.Endpoint.Start, _output.AsArray().AsReadOnlySpan(), SplineOps.Endpoint.End, true, merged);
            else SplineOps.Merge(_output.AsArray().AsReadOnlySpan(), SplineOps.Endpoint.End, _second.AsArray().AsReadOnlySpan(), SplineOps.Endpoint.Start, true, merged);
            Assert.That(merged.Length, Is.EqualTo(points.Length + 1));
            Assert.That(merged[4].Mode, Is.EqualTo(TangentMode.Broken));
            using var restored = Build(merged, SplineType.Bezier, false);
            Assert.That(restored.Length, Is.EqualTo(original.Length).Within(ShapeTolerance * original.Length));
            Assert.That(Deviation(restored, 0.0, original, 0.0, 1.0, original.Length), Is.LessThan(ShapeTolerance * TestSplines.Extent(points)));
        }

        [Test]
        public void MergeWithoutWeldKeepsBothParts([Values] SplineOps.Endpoint firstEnd, [Values] SplineOps.Endpoint secondEnd)
        {
            var a = TestSplines.RandomPoints(28, 5);
            var b = TestSplines.RandomPoints(29, 4);
            SplineOps.Merge(a, firstEnd, b, secondEnd, false, _output);
            Assert.That(_output.Length, Is.EqualTo(a.Length + b.Length));
            using var merged = Build(_output, SplineType.Bezier, false);
            using var first = Build(a, SplineType.Bezier, false);
            using var second = Build(b, SplineType.Bezier, false);
            var tolerance = ExactTolerance * math.max(TestSplines.Extent(a), TestSplines.Extent(b));
            if (firstEnd == SplineOps.Endpoint.End)
            {
                AssertSegmentsMatch(merged, 0, first, 0, first.SegmentCount, false, tolerance);
                var reversed = secondEnd == SplineOps.Endpoint.End;
                AssertSegmentsMatch(merged, a.Length, second, reversed ? second.SegmentCount - 1 : 0, second.SegmentCount, reversed, tolerance);
                Assert.That(_output[a.Length - 1], Is.EqualTo(a[a.Length - 1]));
                Assert.That(_output[a.Length].Position, Is.EqualTo(reversed ? b[b.Length - 1].Position : b[0].Position));
                return;
            }
            var secondReversed = secondEnd == SplineOps.Endpoint.Start;
            AssertSegmentsMatch(merged, 0, second, secondReversed ? second.SegmentCount - 1 : 0, second.SegmentCount, secondReversed, tolerance);
            AssertSegmentsMatch(merged, b.Length, first, 0, first.SegmentCount, false, tolerance);
            Assert.That(_output[b.Length], Is.EqualTo(a[0]));
        }

        [Test]
        public void MergeWithWeldMakesOneBrokenJoint()
        {
            var a = TestSplines.RandomPoints(30, 5);
            var b = TestSplines.RandomPoints(31, 4);
            b[0].Position = a[a.Length - 1].Position;
            SplineOps.Merge(a, SplineOps.Endpoint.End, b, SplineOps.Endpoint.Start, true, _output);
            Assert.That(_output.Length, Is.EqualTo(a.Length + b.Length - 1));
            var joint = _output[a.Length - 1];
            Assert.That(joint.Mode, Is.EqualTo(TangentMode.Broken));
            Assert.That(joint.TangentIn, Is.EqualTo(a[a.Length - 1].TangentIn));
            Assert.That(joint.TangentOut, Is.EqualTo(b[0].TangentOut));
            using var merged = Build(_output, SplineType.Bezier, false);
            using var first = Build(a, SplineType.Bezier, false);
            using var second = Build(b, SplineType.Bezier, false);
            var tolerance = ExactTolerance * math.max(TestSplines.Extent(a), TestSplines.Extent(b));
            AssertSegmentsMatch(merged, 0, first, 0, first.SegmentCount, false, tolerance);
            AssertSegmentsMatch(merged, a.Length - 1, second, 0, second.SegmentCount, false, tolerance);
        }

        [Test]
        public void MergeHandlesEmptyParts()
        {
            SplineOps.Merge(ReadOnlySpan<ControlPoint>.Empty, SplineOps.Endpoint.End, _points, SplineOps.Endpoint.Start, true, _output);
            Assert.That(_output.Length, Is.EqualTo(_points.Length));
            SplineOps.Merge(_points, SplineOps.Endpoint.Start, ReadOnlySpan<ControlPoint>.Empty, SplineOps.Endpoint.Start, true, _output);
            Assert.That(_output.Length, Is.EqualTo(_points.Length));
            SplineOps.Insert(ReadOnlySpan<ControlPoint>.Empty, SplineType.Bezier, false, 0.5f, 0, 0.5f, _output);
            Assert.That(_output.Length, Is.EqualTo(0));
            SplineOps.Split(_points.AsSpan(0, 1), SplineType.Bezier, false, 0.5f, 0, 0.5f, _output, _second);
            Assert.That(_output.Length, Is.EqualTo(1));
            SplineOps.Break(ReadOnlySpan<ControlPoint>.Empty, 2, _output);
            Assert.That(_output.Length, Is.EqualTo(0));
        }

        [Test]
        public void CatmullRomToBezierKeepsShape([Values(0f, 0.5f, 1f)] float alpha, [Values(false, true)] bool closed)
        {
            for (uint seed = 40; seed < 43; seed++)
            {
                var points = TestSplines.RandomPoints(seed, 7);
                using var catmullRom = Build(points, SplineType.CatmullRom, closed, alpha);
                var converted = (ControlPoint[])points.Clone();
                SplineOps.CatmullRomToBezier(converted, closed, alpha);
                using var bezier = Build(converted, SplineType.Bezier, closed);
                Assert.That(bezier.Length, Is.EqualTo(catmullRom.Length).Within(ShapeTolerance * catmullRom.Length));
                Assert.That(Deviation(bezier, 0.0, catmullRom, 0.0, 1.0, catmullRom.Length), Is.LessThan(ShapeTolerance * TestSplines.Extent(points)), $"seed {seed}");
                for (var i = 0; i < converted.Length; i++)
                {
                    var expected = alpha == 0f ? TangentMode.Mirrored : converted[i].Mode;
                    Assert.That(converted[i].Mode, Is.EqualTo(expected));
                    Assert.That(converted[i].Mode, Is.Not.EqualTo(TangentMode.Broken));
                }
            }
        }

        [Test]
        public void CatmullRomTangentsOnlyTouchSelection()
        {
            var points = TestSplines.RandomPoints(44, 6);
            var all = (ControlPoint[])points.Clone();
            SplineOps.CatmullRomToBezier(all, false, 0.5f);
            var some = (ControlPoint[])points.Clone();
            SplineOps.SetCatmullRomTangents(some, new[] { 1, 3, 99, -2 }, false, 0.5f);
            for (var i = 0; i < points.Length; i++) Assert.That(some[i], Is.EqualTo(i == 1 || i == 3 ? all[i] : points[i]), $"point {i}");
        }

        [Test]
        public void CenterAveragesSelection()
        {
            var expected = (_points[2].Position + _points[3].Position + _points[5].Position + _points[7].Position) / 4f;
            Assert.That(math.distance(SplineOps.Center(_points, _selection), expected), Is.LessThan(1e-5f));
            Assert.That(math.distance(SplineOps.Center(_points, new[] { 2, 3, 5, 7, 40, -1 }), expected), Is.LessThan(1e-5f));
            var sum = float3.zero;
            for (var i = 0; i < _points.Length; i++) sum += _points[i].Position;
            Assert.That(math.distance(SplineOps.Center(_points, ReadOnlySpan<int>.Empty), sum / _points.Length), Is.LessThan(1e-5f));
            Assert.That(SplineOps.Center(ReadOnlySpan<ControlPoint>.Empty, ReadOnlySpan<int>.Empty), Is.EqualTo(float3.zero));
        }

        [Test]
        public void MoveCenterToTranslatesSelection()
        {
            var target = new float3(1f, -2f, 3f);
            SplineOps.MoveCenterTo(_work, _selection, target);
            Assert.That(math.distance(SplineOps.Center(_work, _selection), target), Is.LessThan(1e-5f));
            var offset = _work[2].Position - _points[2].Position;
            for (var i = 0; i < _points.Length; i++)
            {
                var moved = Array.IndexOf(_selection, i) >= 0;
                Assert.That(math.distance(_work[i].Position, _points[i].Position + (moved ? offset : float3.zero)), Is.LessThan(1e-5f));
                Assert.That(_work[i].TangentOut, Is.EqualTo(_points[i].TangentOut));
            }
        }

        [Test]
        public void FlattenProjectsOnAxis([Values] SplineOps.Axis axis, [Values] SplineOps.FlattenTarget target)
        {
            var a = (int)axis;
            var plane = SplineOps.Center(_points, _selection)[a];
            SplineOps.Flatten(_work, _selection, axis, target);
            for (var i = 0; i < _points.Length; i++)
            {
                var selected = Array.IndexOf(_selection, i) >= 0;
                var positions = selected && target != SplineOps.FlattenTarget.Tangents;
                var tangents = selected && target != SplineOps.FlattenTarget.Positions;
                Assert.That(_work[i].Position[a], Is.EqualTo(positions ? plane : _points[i].Position[a]));
                Assert.That(_work[i].TangentIn[a], Is.EqualTo(tangents ? 0f : _points[i].TangentIn[a]));
                Assert.That(_work[i].TangentOut[a], Is.EqualTo(tangents ? 0f : _points[i].TangentOut[a]));
                for (var other = 0; other < 3; other++)
                {
                    if (other == a) continue;
                    Assert.That(_work[i].Position[other], Is.EqualTo(_points[i].Position[other]));
                    Assert.That(_work[i].TangentOut[other], Is.EqualTo(_points[i].TangentOut[other]));
                }
            }
        }

        [Test]
        public void MirrorReflectsSelectionThroughCenter([Values] SplineOps.Axis axis)
        {
            var a = (int)axis;
            var center = SplineOps.Center(_points, _selection);
            SplineOps.Mirror(_work, _selection, axis);
            Assert.That(math.distance(SplineOps.Center(_work, _selection), center), Is.LessThan(1e-4f));
            for (var i = 0; i < _points.Length; i++)
            {
                var selected = Array.IndexOf(_selection, i) >= 0;
                var sign = new float3(1f);
                if (selected) sign[a] = -1f;
                var expected = center + (_points[i].Position - center) * sign;
                Assert.That(math.distance(_work[i].Position, selected ? expected : _points[i].Position), Is.LessThan(1e-4f));
                Assert.That(math.distance(_work[i].TangentOut, _points[i].TangentOut * sign), Is.LessThan(1e-6f));
                Assert.That(math.distance(_work[i].Normal, _points[i].Normal * sign), Is.LessThan(1e-6f));
            }
            SplineOps.Mirror(_work, _selection, axis);
            for (var i = 0; i < _points.Length; i++) Assert.That(math.distance(_work[i].Position, _points[i].Position), Is.LessThan(1e-4f));
        }

        [Test]
        public void DistributeEvenlyEqualisesSpacing([Values(SplineType.CatmullRom, SplineType.Bezier)] SplineType type, [Values(false, true)] bool partial)
        {
            var points = GentlePoints(20);
            if (type == SplineType.Bezier) SplineOps.CatmullRomToBezier(points, false, 0.5f);
            using var original = Build(points, type, false);
            var selection = partial ? new[] { 14, 4, 9 } : Array.Empty<int>();
            var first = partial ? 4 : 0;
            var last = partial ? 14 : points.Length - 1;
            var distributed = (ControlPoint[])points.Clone();
            SplineOps.DistributeEvenly(distributed, selection, original);
            using var result = Build(distributed, type, false);
            var distances = result.SegmentDistances;
            var spacing = (distances[last] - distances[first]) / (last - first);
            var worst = 0.0;
            for (var i = first; i < last; i++) worst = math.max(worst, math.abs(distances[i + 1] - distances[i] - spacing) / spacing);
            Debug.Log($"[accuracy] ops-distribute-{type}-{(partial ? "partial" : "all")} spacing error={worst:E2} relative");
            Assert.That(worst, Is.LessThan(1e-3));
            for (var i = 0; i < points.Length; i++)
            {
                if (i > first && i < last) continue;
                Assert.That(distributed[i].Position, Is.EqualTo(points[i].Position), $"point {i}");
            }
        }

        [Test]
        public void MirrorAcrossPlaneMakesSymmetricOpenSpline([Values(false, true)] bool flip, [Values(false, true)] bool weld)
        {
            var points = new[]
            {
                new ControlPoint(new float3(-4f, 1f, 0f)) { TangentIn = new float3(-1f, 0f, 0f), TangentOut = new float3(1f, 0.5f, 0f) },
                new ControlPoint(new float3(-2f, 2f, 0.5f)) { TangentIn = new float3(-0.5f, -0.2f, 0f), TangentOut = new float3(0.5f, 0.2f, 0f) },
                new ControlPoint(new float3(-0.01f, 1.5f, 0f)) { TangentIn = new float3(-0.6f, 0.3f, 0f), TangentOut = new float3(0.6f, -0.3f, 0f) },
                new ControlPoint(new float3(2f, 0f, 0f))
            };
            SplineOps.MirrorAcrossPlane(points, false, SplineOps.Axis.X, float3.zero, flip, weld ? 0.05f : 0.001f, _output);
            var count = _output.Length;
            Assert.That(count, Is.EqualTo(flip ? (weld ? 5 : 6) : (weld ? 3 : 2)));
            Assert.That(_output[flip ? 0 : count - 1].Position, Is.EqualTo(flip ? points[0].Position : points[3].Position));
            for (var i = 0; i < count; i++)
            {
                var mirror = _output[count - 1 - i];
                var reflect = new float3(-1f, 1f, 1f);
                Assert.That(math.distance(_output[i].Position, mirror.Position * reflect), Is.LessThan(1e-6f), $"point {i}");
                if (i == count - 1 - i) continue;
                Assert.That(math.distance(_output[i].TangentIn, mirror.TangentOut * reflect), Is.LessThan(1e-6f), $"tangent {i}");
            }
            if (!weld) return;
            var joint = _output[count / 2];
            Assert.That(joint.Position.x, Is.EqualTo(0f));
            Assert.That(joint.Mode, Is.EqualTo(TangentMode.Broken));
            if (flip) Assert.That(joint.TangentIn, Is.EqualTo(points[2].TangentIn));
            else Assert.That(joint.TangentOut, Is.EqualTo(points[2].TangentOut));
        }

        [Test]
        public void MirrorAcrossPlaneWeldsClosedLoop()
        {
            using var circle = new NativeList<ControlPoint>(8, Allocator.Persistent);
            SplinePrimitives.Ellipse(new float2(3f, 2f), circle);
            for (var i = 0; i < circle.Length; i++) circle.ElementAt(i).Position += new float3(0.4f, 0f, 0f);
            SplineOps.MirrorAcrossPlane(circle.AsArray().AsReadOnlySpan(), true, SplineOps.Axis.X, float3.zero, false, 0.5f, _output);
            Assert.That(_output.Length, Is.EqualTo(4));
            for (var i = 0; i < _output.Length; i++)
            {
                var reflected = _output[i].Position * new float3(-1f, 1f, 1f);
                var found = false;
                for (var j = 0; j < _output.Length; j++) found |= math.distance(_output[j].Position, reflected) < 1e-5f;
                Assert.That(found, Is.True, $"point {i}");
            }
            using var mirrored = Build(_output, SplineType.Bezier, true);
            for (var k = 0; k < 64; k++)
            {
                var p = mirrored.EvaluatePosition(k / 64.0);
                var q = mirrored.EvaluatePosition(mirrored.GetPercent(mirrored.Length - mirrored.GetDistance(k / 64.0)));
                Assert.That(math.abs(p.y - q.y) + math.abs(p.x + q.x), Is.LessThan(1e-3f), $"sample {k}");
            }
        }

        static float3 Forward(NativeSpline spline, int index)
        {
            return spline.EvaluateAtPoint(index).Forward;
        }

        [Test]
        public void SimpleNormalOperations()
        {
            SplineOps.FlipNormals(_work, _selection);
            for (var i = 0; i < _points.Length; i++) Assert.That(_work[i].Normal, Is.EqualTo(Array.IndexOf(_selection, i) >= 0 ? -_points[i].Normal : _points[i].Normal));
            SplineOps.SetNormals(_work, ReadOnlySpan<int>.Empty, new float3(0f, 0f, 2f));
            for (var i = 0; i < _points.Length; i++) Assert.That(_work[i].Normal, Is.EqualTo(new float3(0f, 0f, 1f)));
            SplineOps.SetNormals(_work, ReadOnlySpan<int>.Empty, float3.zero);
            Assert.That(_work[0].Normal, Is.EqualTo(new float3(0f, 0f, 1f)));
            var target = new float3(1f, 20f, -3f);
            SplineOps.LookAtNormals(_work, _selection, target);
            for (var i = 0; i < _selection.Length; i++)
            {
                var point = _work[_selection[i]];
                Assert.That(math.distance(point.Normal, math.normalize(target - point.Position)), Is.LessThan(1e-5f));
            }
        }

        [Test]
        public void CurveNormalOperationsStayPerpendicular()
        {
            var up = new float3(0.2f, 1f, 0.1f);
            SplineOps.AlignNormals(_work, ReadOnlySpan<int>.Empty, up, _spline);
            for (var i = 0; i < _work.Length; i++)
            {
                var forward = Forward(_spline, i);
                Assert.That(math.abs(math.dot(_work[i].Normal, forward)), Is.LessThan(1e-4f), $"align {i}");
                Assert.That(math.length(_work[i].Normal), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(math.dot(_work[i].Normal, up), Is.GreaterThan(0f));
            }
            SplineOps.SetNormals(_work, ReadOnlySpan<int>.Empty, new float3(0.3f, 1f, 0f));
            SplineOps.MakeNormalsPerpendicular(_work, ReadOnlySpan<int>.Empty, _spline);
            for (var i = 0; i < _work.Length; i++)
            {
                Assert.That(math.abs(math.dot(_work[i].Normal, Forward(_spline, i))), Is.LessThan(1e-4f), $"perpendicular {i}");
                Assert.That(math.dot(_work[i].Normal, math.normalize(new float3(0.3f, 1f, 0f))), Is.GreaterThan(0f));
            }
            var before = (ControlPoint[])_work.Clone();
            SplineOps.RotateNormals(_work, ReadOnlySpan<int>.Empty, 90f, _spline);
            for (var i = 0; i < _work.Length; i++)
            {
                Assert.That(math.abs(math.dot(_work[i].Normal, before[i].Normal)), Is.LessThan(1e-4f), $"rotate {i}");
                Assert.That(math.abs(math.dot(_work[i].Normal, Forward(_spline, i))), Is.LessThan(1e-4f));
            }
            SplineOps.RotateNormals(_work, ReadOnlySpan<int>.Empty, 90f, _spline);
            for (var i = 0; i < _work.Length; i++) Assert.That(math.distance(_work[i].Normal, -before[i].Normal), Is.LessThan(1e-4f), $"half turn {i}");
        }

        [Test]
        public void CalculateNormalsMinimisesRotation([Values(false, true)] bool partial)
        {
            var points = new ControlPoint[40];
            for (var i = 0; i < points.Length; i++)
            {
                var angle = 0.4f * i;
                points[i] = new ControlPoint(new float3(4f * math.cos(angle), 0.6f * i, 4f * math.sin(angle))) { Normal = new float3(1f, 0.2f, 0f) };
            }
            using var helix = Build(points, SplineType.CatmullRom, false);
            var selection = partial ? new[] { 5, 6, 7, 8, 9, 10, 11, 12 } : Array.Empty<int>();
            var first = partial ? 5 : 0;
            var last = partial ? 12 : points.Length - 1;
            var result = (ControlPoint[])points.Clone();
            SplineOps.CalculateNormals(result, selection, helix);
            Assert.That(math.dot(result[first].Normal, math.normalize(points[first].Normal)), Is.GreaterThan(0f));
            for (var i = first; i <= last; i++)
            {
                Assert.That(math.abs(math.dot(result[i].Normal, Forward(helix, i))), Is.LessThan(1e-4f), $"perpendicular {i}");
                Assert.That(math.length(result[i].Normal), Is.EqualTo(1f).Within(1e-4f));
                if (i > first) Assert.That(math.dot(result[i].Normal, result[i - 1].Normal), Is.GreaterThan(0.8f), $"flip {i}");
            }
            for (var i = 0; i < points.Length; i++)
            {
                if (i >= first && i <= last) continue;
                Assert.That(result[i].Normal, Is.EqualTo(points[i].Normal));
            }
        }

        static float PolylineLength(NativeList<ControlPoint> points, int first, int last)
        {
            var length = 0f;
            for (var i = first; i < last; i++) length += math.distance(points[i].Position, points[i + 1].Position);
            return length;
        }

        [Test]
        public void CatenaryBySlackHasRequestedLength([Values(0f, 4f)] float rise)
        {
            var points = new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, rise, 0f)) };
            const int inserted = 127;
            SplineOps.CatenaryBySlack(points, false, SplineType.Linear, new float3(0f, -9.8f, 0f), 2f, inserted, _output);
            Assert.That(_output.Length, Is.EqualTo(inserted + 2));
            Assert.That(_output[0].Position, Is.EqualTo(points[0].Position));
            Assert.That(_output[_output.Length - 1].Position, Is.EqualTo(points[1].Position));
            var expected = math.distance(points[0].Position, points[1].Position) + 2f;
            var length = PolylineLength(_output, 0, _output.Length - 1);
            Debug.Log($"[accuracy] ops-catenary-slack rise={rise} length error={math.abs(length - expected) / expected:E2} relative");
            Assert.That(length, Is.EqualTo(expected).Within(1e-4f * expected));
            var lowest = 0;
            for (var i = 0; i < _output.Length; i++)
            {
                Assert.That(_output[i].Position.z, Is.EqualTo(0f).Within(1e-6f));
                if (_output[i].Position.y < _output[lowest].Position.y) lowest = i;
            }
            Assert.That(_output[lowest].Position.y, Is.LessThan(0f));
            var spacing = length / (inserted + 1);
            for (var i = 1; i < _output.Length; i++) Assert.That(math.distance(_output[i - 1].Position, _output[i].Position), Is.EqualTo(spacing).Within(1e-3f * spacing));
            if (rise != 0f) return;
            Assert.That(lowest, Is.EqualTo(64));
            Assert.That(_output[lowest].Position.x, Is.EqualTo(5f).Within(1e-4f));
        }

        [Test]
        public void CatenaryBySagHangsAlongGravity([Values(0f, 3f)] float rise)
        {
            var gravity = math.normalize(new float3(0f, -1f, -1f));
            var points = new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, 0f, 0f) - gravity * rise) };
            SplineOps.CatenaryBySag(points, false, SplineType.Linear, gravity * 3f, 2.5f, 63, _output);
            var chordMiddle = 0.5f * (points[0].Position + points[1].Position);
            if (rise == 0f)
            {
                var middle = _output[32].Position;
                var drop = middle - chordMiddle;
                Assert.That(math.length(drop), Is.EqualTo(2.5f).Within(1e-3f));
                Assert.That(math.dot(math.normalize(drop), gravity), Is.GreaterThan(0.99999f));
                var deepest = float.MinValue;
                for (var i = 0; i < _output.Length; i++) deepest = math.max(deepest, math.dot(_output[i].Position, gravity));
                Assert.That(deepest, Is.EqualTo(math.dot(middle, gravity)).Within(1e-5f));
                return;
            }
            var below = 0;
            while (below < _output.Length - 2 && _output[below + 1].Position.x < 5f) below++;
            var a = _output[below].Position;
            var b = _output[below + 1].Position;
            var atMiddle = math.lerp(a, b, (5f - a.x) / (b.x - a.x));
            Assert.That(math.dot(atMiddle - chordMiddle, gravity), Is.EqualTo(2.5f).Within(5e-3f));
            Assert.That(math.length(atMiddle - chordMiddle - gravity * math.dot(atMiddle - chordMiddle, gravity)), Is.LessThan(5e-3f));
        }

        [Test]
        public void ClosedBezierCatenaryKeepsPointsAndTangents()
        {
            var points = new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(6f, 0f, 0f)), new ControlPoint(new float3(3f, 0f, 5f)) };
            SplineOps.CatenaryBySlack(points, true, SplineType.Bezier, new float3(0f, -1f, 0f), 1f, 3, _output);
            Assert.That(_output.Length, Is.EqualTo(12));
            for (var i = 0; i < points.Length; i++) Assert.That(_output[4 * i].Position, Is.EqualTo(points[i].Position));
            for (var i = 0; i < _output.Length; i++)
            {
                var point = _output[i];
                Assert.That(math.length(point.TangentIn), Is.GreaterThan(0f), $"point {i}");
                Assert.That(math.length(point.TangentOut), Is.GreaterThan(0f), $"point {i}");
                if (i % 4 != 0) Assert.That(point.TangentIn, Is.EqualTo(-point.TangentOut));
            }
            using var spline = Build(_output, SplineType.Bezier, true);
            Assert.That(spline.Length, Is.GreaterThan(6f + 5.83f + 5.83f));
        }

        [Test]
        public void CatenaryDegenerateSpansAreStraight()
        {
            var points = new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(0f, 5f, 0f)), new ControlPoint(new float3(0f, 5f, 0f)) };
            SplineOps.CatenaryBySlack(points, false, SplineType.Linear, new float3(0f, -1f, 0f), 2f, 4, _output);
            Assert.That(_output.Length, Is.EqualTo(3 + 8));
            for (var i = 0; i < 6; i++) Assert.That(math.distance(_output[i].Position, new float3(0f, i, 0f)), Is.LessThan(1e-5f));
            for (var i = 5; i < _output.Length; i++) Assert.That(_output[i].Position, Is.EqualTo(new float3(0f, 5f, 0f)));
            SplineOps.CatenaryBySag(points, false, SplineType.Linear, float3.zero, 2f, 4, _output);
            Assert.That(_output.Length, Is.EqualTo(3));
            SplineOps.CatenaryBySlack(points.AsSpan(0, 1), false, SplineType.Linear, new float3(0f, -1f, 0f), 2f, 4, _output);
            Assert.That(_output.Length, Is.EqualTo(1));
        }

        static void AssertNoAllocation(TestDelegate call)
        {
            call();
            call();
            NoAllocation.Assert(call);
        }

        [Test]
        public void ListOperationsDoNotAllocate()
        {
            AssertNoAllocation(() => SplineOps.Reverse(_work));
            AssertNoAllocation(() => SplineOps.Break(_points, 3, _output));
            AssertNoAllocation(() =>
            {
                SplineOps.Break(_points, 3, _output);
                SplineOps.WeldClosingPoint(_output, 1e-3f);
            });
            AssertNoAllocation(() => SplineOps.Merge(_points, SplineOps.Endpoint.Start, _work, SplineOps.Endpoint.Start, true, _output));
            AssertNoAllocation(() => SplineOps.Insert(_points, SplineType.Bezier, false, 0.5f, 3, 0.4f, _output));
            AssertNoAllocation(() => SplineOps.Insert(_points, SplineType.CatmullRom, true, 0.5f, 3, 0.4f, _output));
            AssertNoAllocation(() => SplineOps.Split(_points, SplineType.Bezier, false, 0.5f, 3, 0.4f, _output, _second));
            AssertNoAllocation(() => SplineOps.Split(_points, SplineType.Bezier, true, 0.5f, 3, 0.4f, _output, _second));
            AssertNoAllocation(() => SplineOps.CatmullRomToBezier(_work, true, 0.5f));
            AssertNoAllocation(() => SplineOps.SetCatmullRomTangents(_work, _selection, false, 1f));
        }

        [Test]
        public void SelectionOperationsDoNotAllocate()
        {
            AssertNoAllocation(() => SplineOps.Center(_points, _selection));
            AssertNoAllocation(() => SplineOps.MoveCenterTo(_work, _selection, new float3(1f, 2f, 3f)));
            AssertNoAllocation(() => SplineOps.Flatten(_work, _selection, SplineOps.Axis.Y, SplineOps.FlattenTarget.Both));
            AssertNoAllocation(() => SplineOps.Mirror(_work, _selection, SplineOps.Axis.Z));
            AssertNoAllocation(() => SplineOps.DistributeEvenly(_work, _selection, _spline));
            AssertNoAllocation(() => SplineOps.MirrorAcrossPlane(_points, false, SplineOps.Axis.X, float3.zero, false, 0.1f, _output));
            AssertNoAllocation(() => SplineOps.MirrorAcrossPlane(_points, true, SplineOps.Axis.Z, new float3(0f, 0f, 4f), true, 0.1f, _output));
        }

        [Test]
        public void NormalOperationsDoNotAllocate()
        {
            AssertNoAllocation(() => SplineOps.FlipNormals(_work, _selection));
            AssertNoAllocation(() => SplineOps.SetNormals(_work, _selection, new float3(0f, 1f, 0f)));
            AssertNoAllocation(() => SplineOps.LookAtNormals(_work, _selection, new float3(0f, 10f, 0f)));
            AssertNoAllocation(() => SplineOps.AlignNormals(_work, _selection, new float3(0f, 1f, 0f), _spline));
            AssertNoAllocation(() => SplineOps.MakeNormalsPerpendicular(_work, _selection, _spline));
            AssertNoAllocation(() => SplineOps.RotateNormals(_work, _selection, 30f, _spline));
            AssertNoAllocation(() => SplineOps.CalculateNormals(_work, ReadOnlySpan<int>.Empty, _spline));
        }

        [Test]
        public void CatenaryDoesNotAllocate()
        {
            AssertNoAllocation(() => SplineOps.CatenaryBySlack(_points, true, SplineType.Bezier, new float3(0f, -1f, 0f), 2f, 8, _output));
            AssertNoAllocation(() => SplineOps.CatenaryBySag(_points, false, SplineType.Linear, new float3(0f, -1f, 0f), 1f, 8, _output));
        }
    }
}
