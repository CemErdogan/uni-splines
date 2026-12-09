using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ArcLengthTests
    {
        const int PointCount = 7;

        static double Percentile(List<double> values, double fraction)
        {
            values.Sort();
            return values[math.min((int)(fraction * values.Count), values.Count - 1)];
        }

        static void Report(string name, List<double> errors)
        {
            Debug.Log($"[accuracy] {name} p50={Percentile(errors, 0.5):E2} p99={Percentile(errors, 0.99):E2} max={Percentile(errors, 1.0):E2} n={errors.Count}");
        }

        static ControlPoint[] ZeroTangentPoints(uint seed, int count)
        {
            var points = TestSplines.RandomPoints(seed, count);
            for (var i = 0; i < count; i++)
            {
                points[i].TangentIn = float3.zero;
                points[i].TangentOut = float3.zero;
            }
            return points;
        }

        static ControlPoint[] OneSidedZeroTangentPoints(uint seed, int count)
        {
            var points = TestSplines.RandomPoints(seed, count);
            for (var i = 0; i < count; i++) points[i].TangentIn = float3.zero;
            return points;
        }

        static ControlPoint[] CuspPoints()
        {
            return new[]
            {
                new ControlPoint(new float3(1f, -1f, 0f)) { TangentOut = new float3(-4f / 3f, 2f, 0f) },
                new ControlPoint(new float3(1f, 1f, 0f)) { TangentIn = new float3(-4f / 3f, -2f, 0f) }
            };
        }

        [Test]
        public void SegmentLengthsMatchReference([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var errors = new List<double>();
            var solveCells = 0;
            var cells = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var points = TestSplines.RandomPoints(seed, PointCount);
                using var spline = TestSplines.Create(points, type, closed);
                var arcs = spline.Arcs;
                for (var s = 0; s < arcs.Length; s++)
                {
                    solveCells += math.countbits(arcs[s].SolveCells);
                    cells += SegmentArc.CellCount;
                }
                var referenceTotal = 0.0;
                for (var s = 0; s < spline.SegmentCount; s++)
                {
                    var reference = ReferenceCurves.ArcLength(points, type, closed, 0.5, s, 0.0, 1.0);
                    referenceTotal += reference;
                    var error = math.abs(arcs[s].Length - reference) / reference;
                    errors.Add(error);
                    Assert.That(error, Is.LessThan(1e-6), $"{type} seed={seed} segment={s}");
                }
                Assert.That(math.abs(spline.Length - referenceTotal) / referenceTotal, Is.LessThan(1e-6));
                Assert.That(spline.CalculateLength(), Is.EqualTo(spline.Length).Within(1e-6f * spline.Length));
            }
            Report($"length-{type}-{(closed ? "closed" : "open")}", errors);
            Debug.Log($"[accuracy] cells-{type}-{(closed ? "closed" : "open")} solve={solveCells} total={cells}");
        }

        [Test]
        public void StraightLinesHaveExactLength([Values] SplineType type)
        {
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(2f * i, i, 0f)) { TangentIn = new float3(-0.4f, -0.2f, 0f), TangentOut = new float3(0.4f, 0.2f, 0f) };
            using var spline = TestSplines.Create(points, type, false);
            var expected = math.distance(points[0].Position, points[4].Position);
            Assert.That(spline.Length, Is.EqualTo(expected).Within(1e-5f * expected));
        }

        [Test]
        public void ZeroTangentBezierHasChordLength()
        {
            var points = ZeroTangentPoints(71, 6);
            using var spline = TestSplines.Create(points, SplineType.Bezier, true);
            var arcs = spline.Arcs;
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var chord = math.distance(points[s].Position, points[(s + 1) % points.Length].Position);
                Assert.That(arcs[s].Length, Is.EqualTo(chord).Within(1e-6f * chord), $"segment {s}");
                Assert.That(arcs[s].SolveCells, Is.EqualTo(0));
            }
        }

        [Test]
        public void StraightBezierHasConstantSpeed([Values(false, true)] bool closed)
        {
            var points = ZeroTangentPoints(72, 6);
            using var spline = TestSplines.Create(points, SplineType.Bezier, closed);
            var segments = spline.Segments;
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var chord = points[(s + 1) % points.Length].Position - points[s].Position;
                Assert.That(segments[s].C1.xyz, Is.EqualTo(chord), $"segment {s}");
                Assert.That(segments[s].C2, Is.EqualTo(float4.zero));
                Assert.That(segments[s].C3, Is.EqualTo(float4.zero));
                Assert.That(spline.Arcs[s].SolveCells, Is.EqualTo(0));
            }
        }

        [Test]
        public void StraightBezierKeepsCubicShape()
        {
            var points = ZeroTangentPoints(73, 6);
            using var spline = TestSplines.Create(points, SplineType.Bezier, false);
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var b0 = TestSplines.ToDouble(points[s].Position);
                var b3 = TestSplines.ToDouble(points[s + 1].Position);
                var tolerance = 1e-5f * (float)math.distance(b0, b3) + 1e-6f;
                for (var i = 0; i <= 64; i++)
                {
                    var u = i / 64.0;
                    var oldCubic = ReferenceCurves.DeCasteljau(b0, b0, b3, b3, u);
                    var straightU = u * u * (3.0 - 2.0 * u);
                    var actual = TestSplines.ToDouble(spline.EvaluatePosition((s + straightU) / spline.SegmentCount));
                    Assert.That(math.distance(actual, oldCubic), Is.LessThan(tolerance), $"segment {s} u={u}");
                }
            }
        }

        [Test]
        public void OneZeroTangentKeepsCubic()
        {
            var points = OneSidedZeroTangentPoints(74, 4);
            using var spline = TestSplines.Create(points, SplineType.Bezier, false);
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                Assert.That(math.lengthsq(spline.Segments[s].C2.xyz) + math.lengthsq(spline.Segments[s].C3.xyz), Is.GreaterThan(0f));
                Assert.That(spline.Arcs[s].SolveCells & (1 << 7), Is.Not.EqualTo(0));
            }
        }

        [Test]
        public void CuspSegmentHasExactLength()
        {
            using var spline = TestSplines.Create(CuspPoints(), SplineType.Bezier, false);
            var expected = 2.0 * (math.pow(13.0, 1.5) - 8.0) / 27.0;
            Assert.That(math.abs(spline.Length - expected) / expected, Is.LessThan(1e-6));
            Assert.That(spline.Arcs[0].SolveCells, Is.Not.EqualTo(0));
            var half = spline.GetPercent(expected * 0.5);
            Assert.That(half, Is.EqualTo(0.5).Within(1e-4));
        }

        [Test]
        public void DuplicatePointsGiveZeroLengthSegments([Values] SplineType type)
        {
            var points = new[]
            {
                new ControlPoint(new float3(0f)), new ControlPoint(new float3(0f)), new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(1f, 2f, 0f))
            };
            using var owner = TestSplines.Create(points, type, false);
            var spline = owner;
            Assert.That(math.isfinite(spline.Length), Is.True);
            for (var mode = 0; mode < 2; mode++)
            {
                spline.SampleMode = (SampleMode)mode;
                for (var i = 0; i <= 20; i++)
                {
                    var percent = spline.GetPercent(spline.Length * i / 20.0);
                    Assert.That(math.isfinite(percent) && percent >= 0.0 && percent <= 1.0, Is.True);
                    Assert.That(TestSplines.IsFinite(spline.Evaluate(i / 20.0)), Is.True);
                    Assert.That(math.isfinite(spline.Travel(i / 20.0, 0.3f)), Is.True);
                }
            }
            using var coincident = TestSplines.Create(new[] { new ControlPoint(new float3(4f)), new ControlPoint(new float3(4f)) }, type, false);
            Assert.That(coincident.Length, Is.EqualTo(0f));
            Assert.That(coincident.GetPercent(1.0), Is.EqualTo(0.0));
            Assert.That(coincident.Travel(0.5, 1f, out var moved), Is.EqualTo(0.5));
            Assert.That(moved, Is.EqualTo(0f));
        }

        static void CollectInverseErrors(ControlPoint[] points, SplineType type, bool closed, bool refine, List<double> errors, double limit)
        {
            using var owner = TestSplines.Create(points, type, closed);
            var spline = owner;
            spline.RefineArcLength = refine;
            var random = new Unity.Mathematics.Random(91);
            var distances = spline.SegmentDistances;
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var length = distances[s + 1] - distances[s];
                for (var q = 0; q < 24; q++)
                {
                    var local = length * random.NextDouble(0.001, 0.999);
                    var scaled = spline.GetPercent(distances[s] + local) * spline.SegmentCount;
                    var segment = math.min((int)math.floor(scaled), spline.SegmentCount - 1);
                    var u = scaled - segment;
                    Assert.That(segment, Is.EqualTo(s));
                    var reached = ReferenceCurves.ArcLength(points, type, closed, 0.5, s, 0.0, u, 128);
                    var error = math.abs(reached - local) / length;
                    errors.Add(error);
                    Assert.That(error, Is.LessThan(limit), $"{type} segment={s} local={local / length}");
                }
            }
        }

        [Test]
        public void InverseMapMatchesReference([Values(false, true)] bool refine)
        {
            var limit = refine ? 3e-6 : 2e-5;
            var errors = new List<double>();
            var irregular = new List<double>();
            for (uint seed = 1; seed <= 3; seed++)
            {
                for (var type = 0; type < 4; type++)
                {
                    CollectInverseErrors(TestSplines.RandomPoints(seed, PointCount), (SplineType)type, seed == 2, refine, errors, limit);
                }
                CollectInverseErrors(ZeroTangentPoints(seed + 10, PointCount), SplineType.Bezier, false, refine, errors, limit);
                CollectInverseErrors(OneSidedZeroTangentPoints(seed + 20, PointCount), SplineType.Bezier, false, refine, irregular, limit);
            }
            CollectInverseErrors(CuspPoints(), SplineType.Bezier, false, refine, irregular, limit);
            Report(refine ? "inverse-refined" : "inverse-cells", errors);
            Report(refine ? "inverse-irregular-refined" : "inverse-irregular", irregular);
        }

        [Test]
        public void UniformStepsAreEvenlySpaced([Values(false, true)] bool refine, [Values(SplineType.CatmullRom, SplineType.Bezier)] SplineType type)
        {
            var points = type == SplineType.Bezier ? ZeroTangentPoints(81, PointCount) : TestSplines.RandomPoints(81, PointCount);
            using var owner = TestSplines.Create(points, type, true);
            var spline = owner;
            spline.SampleMode = SampleMode.Uniform;
            spline.RefineArcLength = refine;
            const int steps = 2000;
            var expected = spline.Length / steps;
            var previous = spline.EvaluatePosition(0.0);
            var errors = new List<double>();
            var knots = spline.SegmentDistances;
            var knot = 1;
            for (var i = 1; i <= steps; i++)
            {
                var position = spline.EvaluatePosition(i / (double)steps);
                var crossesKnot = false;
                while (knot < knots.Length && knots[knot] <= i * (double)expected)
                {
                    crossesKnot = true;
                    knot++;
                }
                if (!crossesKnot || type != SplineType.Bezier) errors.Add(math.abs(math.distance(previous, position) - expected) / expected);
                previous = position;
            }
            Report($"uniform-spacing-{type}{(refine ? "-refined" : "")}", errors);
            Assert.That(Percentile(errors, 1.0), Is.LessThan(1e-2));
        }

        [Test]
        public void TravelRoundTripsAndClamps([Values] SplineType type, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            var points = TestSplines.RandomPoints(82, PointCount);
            using var owner = TestSplines.Create(points, type, false);
            var spline = owner;
            spline.SampleMode = mode;
            var length = spline.Length;
            var random = new Unity.Mathematics.Random(83);
            for (var i = 0; i < 50; i++)
            {
                var start = random.NextDouble(0.2, 0.8);
                var origin = (float)spline.GetDistance(start);
                var distance = random.NextFloat(-0.9f * origin, 0.9f * (length - origin));
                var forward = spline.Travel(start, distance, out var moved);
                Assert.That(moved, Is.EqualTo(distance).Within(1e-4f * length));
                var back = spline.Travel(forward, -distance);
                Assert.That(math.distance(spline.EvaluatePosition(back), spline.EvaluatePosition(start)), Is.LessThan(1e-4f * length));
            }
            Assert.That(spline.Travel(0.9, 2f * length, out var toEnd), Is.EqualTo(1.0));
            Assert.That(toEnd, Is.EqualTo((float)(length - spline.GetDistance(0.9))).Within(1e-4f * length));
            Assert.That(spline.Travel(0.1, -2f * length, out var toStart), Is.EqualTo(0.0));
            Assert.That(toStart, Is.EqualTo((float)-spline.GetDistance(0.1)).Within(1e-4f * length));
        }

        [Test]
        public void FlaggedEndCellsReachExactEnds([Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            using var owner = TestSplines.Create(OneSidedZeroTangentPoints(88, 5), SplineType.Bezier, false);
            var spline = owner;
            spline.SampleMode = mode;
            Assert.That(spline.Arcs[3].SolveCells & (1 << 7), Is.Not.EqualTo(0));
            Assert.That(spline.Travel(0.9, 2f * spline.Length), Is.EqualTo(1.0));
            Assert.That(spline.Travel(0.1, -2f * spline.Length), Is.EqualTo(0.0));
            var total = spline.SegmentDistances[spline.SegmentCount];
            Assert.That(spline.GetPercent(total), Is.EqualTo(1.0));
            Assert.That(spline.GetPercent(0.0), Is.EqualTo(0.0));
            var ends = new double[] { 0.0, total };
            var samples = new CurveSample[2];
            spline.EvaluateAtDistance(ends, samples);
            Assert.That(samples[0].Percent, Is.EqualTo(0.0));
            Assert.That(samples[1].Percent, Is.EqualTo(1.0));
        }

        [Test]
        public void EvaluateAtPointPercentRoundTrips([Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode, [Values(false, true)] bool closed)
        {
            using var owner = TestSplines.Create(TestSplines.RandomPoints(89, PointCount), SplineType.CatmullRom, closed);
            var spline = owner;
            spline.SampleMode = mode;
            for (var k = 0; k < PointCount; k++)
            {
                var atPoint = spline.EvaluateAtPoint(k);
                Assert.That(math.distance(spline.EvaluatePosition(atPoint.Percent), atPoint.Position), Is.LessThan(1e-5f * spline.Length), $"point {k}");
            }
        }

        [Test]
        public void ClosedTravelWraps([Values] SplineType type)
        {
            using var spline = TestSplines.Create(TestSplines.RandomPoints(84, PointCount), type, true);
            var length = spline.Length;
            var wrapped = spline.Travel(0.3, length + 0.1f * length, out var moved);
            Assert.That(moved, Is.EqualTo(1.1f * length).Within(1e-5f * length));
            Assert.That(math.distance(spline.EvaluatePosition(wrapped), spline.EvaluatePosition(spline.Travel(0.3, 0.1f * length))), Is.LessThan(1e-4f * length));
        }

        [Test]
        public void UniformMeaningMatchesHalfLength([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(85, PointCount);
            using var owner = TestSplines.Create(points, type, closed);
            var spline = owner;
            var parametricHalf = spline.GetPercent(spline.Length * 0.5);
            var pointDistances = new double[spline.SegmentCount + 1];
            for (var i = 0; i <= spline.SegmentCount; i++) pointDistances[i] = spline.GetDistance(i / (double)spline.SegmentCount);
            var scaled = parametricHalf * spline.SegmentCount;
            var segment = (int)scaled;
            var referenceHalf = ReferenceCurves.ArcLength(points, type, closed, 0.5, segment, 0.0, scaled - segment);
            var referenceTotal = 0.0;
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var segmentLength = ReferenceCurves.ArcLength(points, type, closed, 0.5, s, 0.0, 1.0, 128);
                if (s < segment) referenceHalf += segmentLength;
                referenceTotal += segmentLength;
            }
            Assert.That(referenceHalf / referenceTotal, Is.EqualTo(0.5).Within(1e-5));
            var parametricPosition = spline.EvaluatePosition(parametricHalf);
            spline.SampleMode = SampleMode.Uniform;
            Assert.That(math.distance(spline.EvaluatePosition(0.5), parametricPosition), Is.LessThan(1e-5f * spline.Length));
            Assert.That(spline.Evaluate(0.5).Percent, Is.EqualTo(0.5));
            Assert.That(spline.GetDistance(0.5), Is.EqualTo(spline.Length * 0.5).Within(1e-6 * spline.Length));
            var previous = -1.0;
            for (var i = 0; i < pointDistances.Length; i++)
            {
                var percent = spline.GetPercent(pointDistances[i]);
                if (closed && i == pointDistances.Length - 1) percent = 1.0;
                Assert.That(percent, Is.GreaterThan(previous));
                previous = percent;
            }
        }

        [Test]
        public void CalculateLengthMatchesReferenceRange([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(86, PointCount);
            using var spline = TestSplines.Create(points, type, false);
            var from = 1.3 / spline.SegmentCount;
            var to = 4.6 / spline.SegmentCount;
            var reference = ReferenceCurves.ArcLength(points, type, false, 0.5, 1, 0.3, 1.0)
                + ReferenceCurves.ArcLength(points, type, false, 0.5, 2, 0.0, 1.0)
                + ReferenceCurves.ArcLength(points, type, false, 0.5, 3, 0.0, 1.0)
                + ReferenceCurves.ArcLength(points, type, false, 0.5, 4, 0.0, 0.6);
            Assert.That(spline.CalculateLength(from, to), Is.EqualTo(reference).Within(2e-6 * reference));
            Assert.That(spline.CalculateLength(to, from), Is.EqualTo(reference).Within(2e-6 * reference));
            Assert.That(spline.CalculateLength(to, from), Is.EqualTo(spline.CalculateLength(from, to)));
        }

        [Test]
        public void DistanceBatchesMatchSingle([Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode, [Values(false, true)] bool closed)
        {
            using var owner = TestSplines.Create(TestSplines.RandomPoints(87, PointCount), SplineType.CatmullRom, closed);
            var spline = owner;
            spline.SampleMode = mode;
            var distances = new double[101];
            for (var i = 0; i < distances.Length; i++) distances[i] = (i / 100.0 * 1.2 - 0.1) * spline.Length;
            var percents = new double[distances.Length];
            var samples = new CurveSample[distances.Length];
            var positions = new float3[distances.Length];
            spline.GetPercents(distances, percents);
            spline.EvaluateAtDistance(distances, samples);
            spline.EvaluatePositionsAtDistance(distances, positions);
            for (var i = 0; i < distances.Length; i++)
            {
                Assert.That(percents[i], Is.EqualTo(spline.GetPercent(distances[i])));
                Assert.That(math.distance(samples[i].Position, spline.EvaluatePosition(percents[i])), Is.LessThan(1e-5f * spline.Length));
                Assert.That(samples[i].Percent, Is.EqualTo(percents[i]).Within(1e-6));
                Assert.That(positions[i], Is.EqualTo(samples[i].Position));
            }
        }
    }
}
