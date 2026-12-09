using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ProjectionTests
    {
        const float RelativeTolerance = 1e-5f;
        const int QueriesPerSpline = 96;

        sealed class Reference
        {
            const int SamplesPerSegment = 4096;
            const int GoldenIterations = 60;

            readonly double3[] _coefficients;
            readonly double[] _distances = new double[SamplesPerSegment + 1];
            readonly bool _closed;

            public readonly int SegmentCount;

            public Reference(ControlPoint[] points, SplineType type, bool closed, double alpha)
            {
                _closed = closed;
                SegmentCount = points.Length < 2 ? 0 : closed ? points.Length : points.Length - 1;
                _coefficients = new double3[SegmentCount * 4];
                for (var s = 0; s < SegmentCount; s++)
                {
                    var q0 = ReferenceCurves.SegmentPosition(points, type, closed, alpha, s, 0.0);
                    var q1 = ReferenceCurves.SegmentPosition(points, type, closed, alpha, s, 1.0 / 3.0);
                    var q2 = ReferenceCurves.SegmentPosition(points, type, closed, alpha, s, 2.0 / 3.0);
                    var q3 = ReferenceCurves.SegmentPosition(points, type, closed, alpha, s, 1.0);
                    var d1 = q1 - q0;
                    var d2 = q2 - 2.0 * q1 + q0;
                    var d3 = q3 - 3.0 * q2 + 3.0 * q1 - q0;
                    _coefficients[s * 4] = q0;
                    _coefficients[s * 4 + 1] = 3.0 * (d1 - d2 / 2.0 + d3 / 3.0);
                    _coefficients[s * 4 + 2] = 9.0 * (d2 - d3) / 2.0;
                    _coefficients[s * 4 + 3] = 27.0 * d3 / 6.0;
                }
            }

            public double3 Position(int segment, double u)
            {
                var k = segment * 4;
                return _coefficients[k] + u * (_coefficients[k + 1] + u * (_coefficients[k + 2] + u * _coefficients[k + 3]));
            }

            public double3 PositionAt(double x)
            {
                var segment = math.clamp((int)math.floor(x), 0, SegmentCount - 1);
                return Position(segment, x - segment);
            }

            public double Gap(double a, double b)
            {
                var gap = math.abs(a - b);
                return _closed ? math.min(gap, SegmentCount - gap) : gap;
            }

            public void Nearest(double3 query, double from, double to, out double x, out double distance)
            {
                var bestSq = double.MaxValue;
                x = from;
                for (var s = 0; s < SegmentCount; s++)
                {
                    var start = math.max(0.0, from - s);
                    var end = math.min(1.0, to - s);
                    if (start > end) continue;
                    var count = math.max(8, (int)math.ceil(SamplesPerSegment * (end - start)));
                    for (var k = 0; k <= count; k++) _distances[k] = math.lengthsq(Position(s, start + (end - start) * k / count) - query);
                    for (var k = 0; k <= count; k++)
                    {
                        if (k > 0 && _distances[k - 1] < _distances[k]) continue;
                        if (k < count && _distances[k + 1] < _distances[k]) continue;
                        var low = start + (end - start) * math.max(k - 1, 0) / count;
                        var high = start + (end - start) * math.min(k + 1, count) / count;
                        var u = Golden(s, query, low, high, out var distanceSq);
                        if (distanceSq >= bestSq) continue;
                        bestSq = distanceSq;
                        x = s + u;
                    }
                }
                distance = math.sqrt(bestSq);
            }

            double Golden(int segment, double3 query, double low, double high, out double distanceSq)
            {
                var ratio = (math.sqrt(5.0) - 1.0) / 2.0;
                var a = high - ratio * (high - low);
                var b = low + ratio * (high - low);
                var fa = math.lengthsq(Position(segment, a) - query);
                var fb = math.lengthsq(Position(segment, b) - query);
                for (var i = 0; i < GoldenIterations; i++)
                {
                    if (fa < fb)
                    {
                        high = b;
                        b = a;
                        fb = fa;
                        a = high - ratio * (high - low);
                        fa = math.lengthsq(Position(segment, a) - query);
                    }
                    else
                    {
                        low = a;
                        a = b;
                        fa = fb;
                        b = low + ratio * (high - low);
                        fb = math.lengthsq(Position(segment, b) - query);
                    }
                }
                var candidates = new[] { low, high, a, b };
                var best = low;
                distanceSq = double.MaxValue;
                for (var i = 0; i < candidates.Length; i++)
                {
                    var value = math.lengthsq(Position(segment, candidates[i]) - query);
                    if (value >= distanceSq) continue;
                    distanceSq = value;
                    best = candidates[i];
                }
                return best;
            }
        }

        sealed class Stats
        {
            public readonly List<double> Excess = new List<double>();
            public readonly List<double> PointError = new List<double>();
            public int WrongMinima;
            public int Ties;

            public void Report(string name)
            {
                Debug.Log($"[accuracy] {name} excess p50={Percentile(Excess, 0.5):E2} p99={Percentile(Excess, 0.99):E2} max={Percentile(Excess, 1.0):E2} point-error p99={Percentile(PointError, 0.99):E2} max={Percentile(PointError, 1.0):E2} wrong-minima={WrongMinima} ties={Ties} n={Excess.Count}");
            }
        }

        static double Percentile(List<double> values, double fraction)
        {
            if (values.Count == 0) return 0.0;
            values.Sort();
            return values[math.min((int)(fraction * values.Count), values.Count - 1)];
        }

        static float Scale(float extent, float3 query)
        {
            return extent + math.cmax(math.abs(query));
        }

        static float Tolerance(float extent, float3 query)
        {
            return RelativeTolerance * Scale(extent, query);
        }

        static float3 ToFloat(double3 value)
        {
            return new float3((float)value.x, (float)value.y, (float)value.z);
        }

        static List<float3> Queries(Reference reference, ControlPoint[] points, uint seed, int count)
        {
            var random = new Unity.Mathematics.Random(seed * 7919u + 17u);
            var extent = math.max(TestSplines.Extent(points), 1e-3f);
            var center = float3.zero;
            for (var i = 0; i < points.Length; i++) center += points[i].Position / points.Length;
            var queries = new List<float3>();
            for (var i = 0; i < points.Length; i++)
            {
                queries.Add(points[i].Position);
                queries.Add(points[i].Position + points[i].TangentOut);
            }
            var n = reference.SegmentCount;
            var startDirection = math.normalizesafe(ToFloat(reference.PositionAt(1e-3) - reference.PositionAt(0.0)), new float3(1f, 0f, 0f));
            var endDirection = math.normalizesafe(ToFloat(reference.PositionAt(n) - reference.PositionAt(n - 1e-3)), new float3(1f, 0f, 0f));
            queries.Add(ToFloat(reference.PositionAt(0.0)) - startDirection * extent * 0.3f);
            queries.Add(ToFloat(reference.PositionAt(n)) + endDirection * extent * 0.3f);
            while (queries.Count < count)
            {
                var onCurve = ToFloat(reference.PositionAt(random.NextDouble(0.0, n)));
                switch (queries.Count % 4)
                {
                    case 0:
                        queries.Add(onCurve);
                        break;
                    case 1:
                        queries.Add(onCurve + random.NextFloat3Direction() * extent * random.NextFloat(0f, 0.05f));
                        break;
                    case 2:
                        queries.Add(center + random.NextFloat3(-1f, 1f) * extent);
                        break;
                    default:
                        queries.Add(center + random.NextFloat3Direction() * extent * random.NextFloat(2f, 10f));
                        break;
                }
            }
            return queries;
        }

        static void CheckExact(NativeSpline spline, Reference reference, ControlPoint[] worldPoints, List<float3> queries, Stats stats, string name)
        {
            var extent = TestSplines.Extent(worldPoints);
            var n = reference.SegmentCount;
            foreach (var query in queries)
            {
                var nearest = spline.ProjectPoint(query);
                reference.Nearest(new double3(query.x, query.y, query.z), 0.0, n, out var x, out var distance);
                var tolerance = Tolerance(extent, query);
                var excess = nearest.Distance - distance;
                var expected = reference.PositionAt(x);
                var pointError = math.length(new double3(nearest.Position.x, nearest.Position.y, nearest.Position.z) - expected);
                stats.Excess.Add(math.max(excess, 0.0));
                var differentPoint = reference.Gap(nearest.Percent * n, x) > 1e-3 && pointError > tolerance;
                if (differentPoint && excess <= tolerance) stats.Ties++;
                else stats.PointError.Add(pointError / Scale(extent, query));
                if (excess > tolerance) stats.WrongMinima++;
                Assert.That(nearest.Percent, Is.InRange(0.0, 1.0), name);
                Assert.That(excess, Is.LessThanOrEqualTo(tolerance), $"{name} query {query} ours {nearest.Percent * n} reference {x}");
                Assert.That(math.abs(nearest.Distance - math.distance(nearest.Position, query)), Is.LessThanOrEqualTo(tolerance), name);
                Assert.That(math.distance(spline.EvaluatePosition(nearest.Percent), nearest.Position), Is.LessThanOrEqualTo(tolerance), name);
            }
        }

        static void CheckCached(NativeSpline spline, Reference reference, ControlPoint[] worldPoints, List<float3> queries, Stats stats)
        {
            var extent = TestSplines.Extent(worldPoints);
            var n = reference.SegmentCount;
            foreach (var query in queries)
            {
                var nearest = spline.ProjectPointCached(query);
                reference.Nearest(new double3(query.x, query.y, query.z), 0.0, n, out var x, out var distance);
                var error = math.abs(nearest.Distance - distance);
                stats.Excess.Add(error);
                var pointError = math.length(new double3(nearest.Position.x, nearest.Position.y, nearest.Position.z) - reference.PositionAt(x));
                stats.PointError.Add(pointError / Scale(extent, query));
                if (pointError > 0.05f * extent && nearest.Distance - distance > Tolerance(extent, query)) stats.WrongMinima++;
                Assert.That(nearest.Percent, Is.InRange(0.0, 1.0));
                Assert.That(math.abs(nearest.Distance - math.distance(nearest.Position, query)), Is.LessThanOrEqualTo(Tolerance(extent, query)));
            }
        }

        static ControlPoint[] DuplicatePoints(uint seed, int count)
        {
            var points = TestSplines.RandomPoints(seed, count);
            points[3] = points[2];
            points[count - 1].Position = points[count - 2].Position;
            return points;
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

        static ControlPoint[] LoopPoints()
        {
            return new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)) { TangentOut = new float3(12f, 8f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(0.5f, 0f, 0.2f)) { TangentIn = new float3(-12f, 8f, 0f), TangentOut = new float3(6f, -9f, 1f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(-1f, 0.5f, 0f)) { TangentIn = new float3(5f, 9f, -1f), TangentOut = new float3(0.01f, 0f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(3f, -1f, 0f)) { TangentIn = new float3(0f, 0f, 0f), Mode = TangentMode.Broken }
            };
        }

        static ControlPoint[] CuspPoints(float perturbation)
        {
            return new[]
            {
                new ControlPoint(new float3(1f, -1f, 0f)) { TangentOut = new float3(-4f / 3f + perturbation, 2f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(1f, 1f, 0f)) { TangentIn = new float3(-4f / 3f, -2f, 0f), TangentOut = new float3(1f, 1f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(2f, 0f, 0f)) { TangentIn = new float3(0f, 2f, 0f), Mode = TangentMode.Broken }
            };
        }

        [Test]
        public void ExactAndCachedMatchReference([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var exact = new Stats();
            var cached = new Stats();
            for (uint seed = 1; seed <= 4; seed++)
            {
                var points = seed == 4 ? DuplicatePoints(seed, 8) : TestSplines.RandomPoints(seed, 8);
                var alpha = seed == 4 && type == SplineType.CatmullRom ? 0f : 0.5f;
                using var spline = TestSplines.Create(points, type, closed, alpha);
                var reference = new Reference(points, type, closed, alpha);
                var queries = Queries(reference, points, seed, QueriesPerSpline);
                CheckExact(spline, reference, points, queries, exact, $"{type}-{closed}-{seed}");
                CheckCached(spline, reference, points, queries, cached);
            }
            var name = $"{type}-{(closed ? "closed" : "open")}";
            exact.Report($"project-exact-{name}");
            cached.Report($"project-cached-rate10-{name}");
        }

        [Test]
        public void ExactHandlesFoldedAndDegenerateCurves()
        {
            var stats = new Stats();
            var cases = new List<(ControlPoint[] points, SplineType type, bool closed)>
            {
                (LoopPoints(), SplineType.Bezier, false),
                (LoopPoints(), SplineType.Bezier, true),
                (CuspPoints(0f), SplineType.Bezier, false),
                (CuspPoints(1e-3f), SplineType.Bezier, false),
                (ZeroTangentPoints(5, 8), SplineType.Bezier, false),
                (ZeroTangentPoints(6, 8), SplineType.Bezier, true),
                (DuplicatePoints(7, 8), SplineType.Bezier, true),
                (DuplicatePoints(8, 8), SplineType.BSpline, false),
                (DuplicatePoints(9, 8), SplineType.Linear, true),
                (TestSplines.RandomPoints(10, 2), SplineType.CatmullRom, false),
                (TestSplines.RandomPoints(11, 2), SplineType.Bezier, true),
                (TestSplines.RandomPoints(12, 2), SplineType.Linear, false)
            };
            for (var i = 0; i < cases.Count; i++)
            {
                var (points, type, closed) = cases[i];
                using var spline = TestSplines.Create(points, type, closed);
                var reference = new Reference(points, type, closed, 0.5);
                CheckExact(spline, reference, points, Queries(reference, points, (uint)i + 1, 160), stats, $"case-{i}");
            }
            stats.Report("project-exact-folded-degenerate");
        }

        [Test]
        public void EmptyAndSinglePointSplines()
        {
            var query = new float3(1f, 2f, 3f);
            using var empty = TestSplines.Create(new ControlPoint[0], SplineType.CatmullRom, false);
            var nearest = empty.ProjectPoint(query);
            Assert.That(nearest.Percent, Is.EqualTo(0.0));
            Assert.That(nearest.Distance, Is.EqualTo(math.length(query)).Within(1e-5f));
            Assert.That(empty.ProjectPointCached(query).Percent, Is.EqualTo(0.0));
            var point = new ControlPoint(new float3(-2f, 4f, 1f));
            using var single = TestSplines.Create(new[] { point }, SplineType.Bezier, true);
            nearest = single.ProjectPointNear(query, 0.5);
            Assert.That(nearest.Percent, Is.EqualTo(0.0));
            Assert.That(nearest.Position, Is.EqualTo(point.Position));
            Assert.That(nearest.Distance, Is.EqualTo(math.distance(point.Position, query)).Within(1e-5f));
            single.Project(query, out CurveSample sample);
            Assert.That(sample.Position, Is.EqualTo(point.Position));
            single.ProjectCached(query, out CurveSample cachedSample);
            Assert.That(cachedSample.Position, Is.EqualTo(point.Position));
        }

        [Test]
        public void RangeRestrictedProjectionStaysInRange([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(21, 7);
            using var spline = TestSplines.Create(points, type, closed);
            var reference = new Reference(points, type, closed, 0.5);
            var n = reference.SegmentCount;
            var extent = TestSplines.Extent(points);
            var random = new Unity.Mathematics.Random(5);
            var queries = Queries(reference, points, 3, 64);
            for (var i = 0; i < queries.Count; i++)
            {
                var a = random.NextDouble();
                var b = i % 8 == 0 ? a : random.NextDouble();
                var from = math.min(a, b);
                var to = math.max(a, b);
                var query = queries[i];
                var nearest = spline.ProjectPoint(query, to, from);
                reference.Nearest(new double3(query.x, query.y, query.z), from * n, to * n, out _, out var distance);
                Assert.That(nearest.Percent, Is.InRange(from, to));
                Assert.That(nearest.Distance - distance, Is.LessThanOrEqualTo(Tolerance(extent, query)), $"range {from}..{to}");
                Assert.That(spline.ProjectNear(query, random.NextDouble(), from, to), Is.InRange(from, to));
                var cached = spline.ProjectPointCached(query, from, to);
                Assert.That(cached.Percent, Is.InRange(from, to));
                spline.ProjectCached(query, out CurveSample cachedSample, from, to);
                Assert.That(cachedSample.Percent, Is.InRange(from, to));
            }
        }

        [Test]
        public void WarmStartMatchesCold([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(31, 9);
            using var spline = TestSplines.Create(points, type, closed);
            var extent = TestSplines.Extent(points);
            var random = new Unity.Mathematics.Random(77);
            var hint = 0.0;
            var excess = new List<double>();
            for (var i = 0; i < 400; i++)
            {
                var t = i / 399f;
                var query = new float3(math.cos(t * 9f), math.sin(t * 7f), math.sin(t * 5f)) * extent * (i % 2 == 0 ? 0.4f : 2f);
                var cold = spline.ProjectPoint(query);
                var warm = spline.ProjectPointNear(query, i % 3 == 0 ? random.NextDouble() : hint);
                hint = warm.Percent;
                var band = 1e-5f * cold.Distance + 1e-6f * math.cmax(math.abs(query));
                excess.Add(warm.Distance - cold.Distance);
                Assert.That(warm.Distance - cold.Distance, Is.LessThanOrEqualTo(band + Tolerance(extent, query)));
                Assert.That(math.abs(spline.ProjectPointNear(query, hint).Distance - warm.Distance), Is.LessThanOrEqualTo(band + Tolerance(extent, query)));
            }
            Debug.Log($"[accuracy] project-warm-vs-cold-{type}-{(closed ? "closed" : "open")} excess p50={Percentile(excess, 0.5):E2} max={Percentile(excess, 1.0):E2} n={excess.Count}");
        }

        static int CountBranchFlips(NativeSpline spline, float4x4 matrix, float3 from, float3 to, int steps, bool warm, double splitPercent, double hint)
        {
            var flips = 0;
            var side = hint < splitPercent;
            for (var i = 0; i <= steps; i++)
            {
                var local = math.lerp(from, to, (float)i / steps);
                var query = math.transform(matrix, local);
                var percent = warm ? spline.ProjectNear(query, hint) : spline.Project(query);
                var current = percent < splitPercent;
                if (i > 0 && current != side) flips++;
                side = current;
                hint = percent;
            }
            return flips;
        }

        [Test]
        public void WarmStartDoesNotFlickerBetweenEqualBranches()
        {
            var matrix = float4x4.TRS(new float3(1234.5f, -87.25f, 431f), quaternion.Euler(0.37f, 1.21f, -0.53f), new float3(1f));
            var hairpin = new[]
            {
                new ControlPoint(new float3(10f, 1f, 0f)),
                new ControlPoint(new float3(0f, 1f, 0f)),
                new ControlPoint(new float3(0f, -1f, 0f)),
                new ControlPoint(new float3(10f, -1f, 0f))
            };
            using var lines = TestSplines.Create(hairpin, SplineType.Linear, false);
            lines.SetTransform(matrix);
            lines.Rebuild();
            var coldFlips = CountBranchFlips(lines, matrix, new float3(1f, 0f, 0f), new float3(9f, 0f, 0f), 400, false, 0.5, 0.1);
            var warmFlips = CountBranchFlips(lines, matrix, new float3(1f, 0f, 0f), new float3(9f, 0f, 0f), 400, true, 0.5, 0.1);
            var curved = new[]
            {
                new ControlPoint(new float3(10f, 1f, 0f)) { TangentOut = new float3(-3f, 2f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(0f, 1f, 0f)) { TangentIn = new float3(3f, 1f, 0f), TangentOut = new float3(-2f, 0f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(0f, -1f, 0f)) { TangentIn = new float3(-2f, 0f, 0f), TangentOut = new float3(3f, -1f, 0f), Mode = TangentMode.Broken },
                new ControlPoint(new float3(10f, -1f, 0f)) { TangentIn = new float3(-3f, -2f, 0f), Mode = TangentMode.Broken }
            };
            using var arcs = TestSplines.Create(curved, SplineType.Bezier, false);
            arcs.SetTransform(matrix);
            arcs.Rebuild();
            var curvedColdFlips = CountBranchFlips(arcs, matrix, new float3(2f, 0f, 0f), new float3(9f, 0f, 0f), 400, false, 0.5, 0.1);
            var curvedWarmFlips = CountBranchFlips(arcs, matrix, new float3(2f, 0f, 0f), new float3(9f, 0f, 0f), 400, true, 0.5, 0.1);
            var cross = new[]
            {
                new ControlPoint(new float3(-5f, 0f, 0f)),
                new ControlPoint(new float3(5f, 0f, 0f)),
                new ControlPoint(new float3(0f, 5f, 0f)),
                new ControlPoint(new float3(0f, -5f, 0f))
            };
            using var crossing = TestSplines.Create(cross, SplineType.Linear, false);
            crossing.SetTransform(matrix);
            crossing.Rebuild();
            var crossingHint = 0.1 / 3.0;
            var crossingJumps = 0;
            for (var i = 0; i <= 400; i++)
            {
                var query = math.transform(matrix, new float3(math.lerp(-4f, 4f, i / 400f), 0f, 0f));
                var percent = crossing.ProjectNear(query, crossingHint);
                if (math.abs(percent - crossingHint) > 0.01) crossingJumps++;
                crossingHint = percent;
            }
            Debug.Log($"[accuracy] project-medial-axis flips cold={coldFlips} warm={warmFlips} curved-cold={curvedColdFlips} curved-warm={curvedWarmFlips} crossing-jumps={crossingJumps}");
            Assert.That(warmFlips, Is.EqualTo(0));
            Assert.That(curvedWarmFlips, Is.EqualTo(0));
            Assert.That(crossingJumps, Is.EqualTo(0));
        }

        [Test]
        public void TransformedSplinesMatchReference([Values(0, 1, 2, 3)] int kind, [Values(SplineType.CatmullRom, SplineType.Bezier)] SplineType type)
        {
            var points = TestSplines.RandomPoints(41, 8);
            var matrix = TestSplines.Matrix(kind);
            using var spline = TestSplines.Create(points, type, kind % 2 == 1);
            spline.SetTransform(matrix);
            spline.Rebuild();
            var world = TestSplines.TransformPoints(points, matrix);
            var reference = new Reference(world, type, kind % 2 == 1, 0.5);
            var stats = new Stats();
            var queries = Queries(reference, world, 4, QueriesPerSpline);
            CheckExact(spline, reference, world, queries, stats, $"transform-{kind}");
            CheckCached(spline, reference, world, queries, new Stats());
            stats.Report($"project-exact-transform{kind}-{type}");
        }

        [Test]
        public void UniformModeReturnsArcLengthParameter([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(51, 8);
            var matrix = TestSplines.Matrix(1);
            using var owner = TestSplines.Create(points, type, false);
            var spline = owner;
            spline.SampleMode = SampleMode.Uniform;
            spline.SetTransform(matrix);
            spline.Rebuild();
            var world = TestSplines.TransformPoints(points, matrix);
            var reference = new Reference(world, type, false, 0.5);
            var extent = TestSplines.Extent(world);
            var roundTrip = new List<double>();
            foreach (var query in Queries(reference, world, 6, QueriesPerSpline))
            {
                var nearest = spline.ProjectPoint(query);
                reference.Nearest(new double3(query.x, query.y, query.z), 0.0, reference.SegmentCount, out _, out var distance);
                Assert.That(nearest.Distance - distance, Is.LessThanOrEqualTo(Tolerance(extent, query)));
                var error = math.distance(spline.EvaluatePosition(nearest.Percent), nearest.Position);
                roundTrip.Add(error / extent);
                Assert.That(error, Is.LessThanOrEqualTo(1e-4f * extent));
                var length = spline.Length;
                Assert.That(spline.GetDistance(nearest.Percent), Is.EqualTo(nearest.Percent * length).Within(1e-4 * length));
                spline.ProjectCached(query, out CurveSample cached);
                Assert.That(math.distance(spline.EvaluatePosition(cached.Percent), cached.Position), Is.LessThanOrEqualTo(0.05f * extent));
            }
            Debug.Log($"[accuracy] project-uniform-roundtrip-{type} p50={Percentile(roundTrip, 0.5):E2} max={Percentile(roundTrip, 1.0):E2} n={roundTrip.Count}");
        }

        [Test]
        public void CachedErrorShrinksWithSampleRate([Values(SplineType.CatmullRom, SplineType.Bezier)] SplineType type)
        {
            var points = TestSplines.RandomPoints(61, 8);
            var reference = new Reference(points, type, false, 0.5);
            var queries = Queries(reference, points, 8, QueriesPerSpline);
            var distances = new double[queries.Count];
            for (var i = 0; i < queries.Count; i++) reference.Nearest(new double3(queries[i].x, queries[i].y, queries[i].z), 0.0, reference.SegmentCount, out _, out distances[i]);
            using var owner = TestSplines.Create(points, type, false);
            var spline = owner;
            var previous = double.MaxValue;
            var rates = new[] { 4, 8, 16, 32, 64 };
            var line = "";
            foreach (var rate in rates)
            {
                spline.SampleRate = rate;
                spline.Rebuild();
                var errors = new List<double>();
                for (var i = 0; i < queries.Count; i++) errors.Add(math.abs(spline.ProjectPointCached(queries[i]).Distance - distances[i]));
                var p99 = Percentile(errors, 0.99);
                line += $" rate{rate}: p50={Percentile(errors, 0.5):E2} p99={p99:E2} max={Percentile(errors, 1.0):E2}";
                Assert.That(p99, Is.LessThan(previous));
                previous = p99;
            }
            Debug.Log($"[accuracy] project-cached-rate-{type}{line}");
        }

        [Test]
        public void SampleOverloadsAgreeWithEvaluate([Values] SampleMode mode)
        {
            var points = TestSplines.RandomPoints(71, 8);
            using var owner = TestSplines.Create(points, SplineType.CatmullRom, true);
            var spline = owner;
            spline.SampleMode = mode;
            spline.SetTransform(TestSplines.Matrix(0));
            spline.Rebuild();
            var random = new Unity.Mathematics.Random(3);
            for (var i = 0; i < 64; i++)
            {
                var query = random.NextFloat3(-30f, 30f);
                var nearest = spline.ProjectPoint(query);
                spline.Project(query, out CurveSample sample);
                Assert.That(sample.Percent, Is.EqualTo(nearest.Percent));
                Assert.That(math.distance(sample.Position, nearest.Position), Is.LessThan(1e-5f));
                Assert.That(spline.Project(query), Is.EqualTo(nearest.Percent));
                var evaluated = spline.Evaluate(sample.Percent);
                Assert.That(math.distance(evaluated.Position, sample.Position), Is.LessThan(5e-3f));
                Assert.That(math.dot(evaluated.Forward, sample.Forward), Is.GreaterThan(0.999f));
                Assert.That(math.dot(evaluated.Up, sample.Up), Is.GreaterThan(0.999f));
                spline.ProjectNear(query, nearest.Percent, out CurveSample warm);
                var coldDistance = math.distance(sample.Position, query);
                Assert.That(math.distance(warm.Position, query) - coldDistance, Is.LessThan(1e-4f * coldDistance + 1e-5f * math.cmax(math.abs(query))));
                var cached = spline.ProjectPointCached(query);
                spline.ProjectCached(query, out CurveSample cachedSample);
                Assert.That(cachedSample.Percent, Is.EqualTo(cached.Percent));
                Assert.That(math.distance(cachedSample.Position, cached.Position), Is.LessThan(1e-4f));
                Assert.That(spline.ProjectCached(query), Is.EqualTo(cached.Percent));
            }
        }

        [Test]
        public unsafe void BatchMatchesSingle()
        {
            var points = TestSplines.RandomPoints(81, 12);
            using var spline = TestSplines.Create(points, SplineType.Bezier, false);
            var random = new Unity.Mathematics.Random(9);
            using var positions = new NativeArray<float3>(200, Allocator.Persistent);
            using var exact = new NativeArray<NearestPoint>(200, Allocator.Persistent);
            using var cached = new NativeArray<NearestPoint>(200, Allocator.Persistent);
            var input = positions;
            for (var i = 0; i < input.Length; i++) input[i] = random.NextFloat3(-15f, 15f);
            spline.Project(positions, exact, 0.2, 0.9);
            spline.ProjectCached(positions, cached, 0.2, 0.9);
            var span = new NearestPoint[200];
            spline.Project(positions.AsReadOnlySpan(), span);
            for (var i = 0; i < input.Length; i++)
            {
                var single = spline.ProjectPoint(input[i], 0.2, 0.9);
                Assert.That(exact[i].Percent, Is.EqualTo(single.Percent));
                Assert.That(exact[i].Distance, Is.EqualTo(single.Distance));
                Assert.That(cached[i].Percent, Is.EqualTo(spline.ProjectPointCached(input[i], 0.2, 0.9).Percent));
                Assert.That(span[i].Percent, Is.EqualTo(spline.Project(input[i])));
            }
        }

        [Test]
        public void CachedFallsBackToExactWithoutSamples()
        {
            var points = TestSplines.RandomPoints(91, 6);
            using var owner = TestSplines.Create(points, SplineType.CatmullRom, false);
            var spline = owner;
            spline.BakeSamples = false;
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(0));
            var query = new float3(3f, -2f, 7f);
            Assert.That(spline.ProjectPointCached(query).Percent, Is.EqualTo(spline.Project(query)));
        }
    }
}
