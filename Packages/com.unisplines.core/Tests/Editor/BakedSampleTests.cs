using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class BakedSampleTests
    {
        const int PointCount = 7;

        static bool BitEqual<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where T : unmanaged
        {
            return MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));
        }

        static double Percentile(List<double> values, double fraction)
        {
            values.Sort();
            return values[math.min((int)(fraction * values.Count), values.Count - 1)];
        }

        static NativeSpline Create(ControlPoint[] points, SplineType type, bool closed, SampleMode mode, bool transformed)
        {
            var spline = TestSplines.Create(points, type, closed);
            spline.SampleMode = mode;
            spline.LinearAverageDirection = type == SplineType.Linear;
            if (transformed) spline.SetTransform(TestSplines.Matrix(1));
            spline.Rebuild();
            return spline;
        }

        static bool IsJoint(NativeSpline spline, int index, out int point)
        {
            var starts = spline.SegmentSampleStarts;
            for (var segment = 0; segment < starts.Length; segment++)
            {
                if (starts[segment] != index) continue;
                point = segment;
                return spline.SampleMode != SampleMode.Uniform;
            }
            point = -1;
            return false;
        }

        [Test]
        public void SamplesMatchExactEvaluation([Values] SplineType type, [Values(false, true)] bool closed, [Values] SampleMode mode, [Values(false, true)] bool transformed)
        {
            var points = TestSplines.RandomPoints(201, PointCount);
            using var spline = Create(points, type, closed, mode, transformed);
            var tolerance = 2e-6f * spline.Length + 1e-5f;
            var last = spline.SampleCount - 1;
            for (var i = 0; i < spline.SampleCount; i++)
            {
                spline.GetSample(i, out var sample);
                Assert.That(sample.Position, Is.EqualTo(spline.BakedSamples[i].Position));
                Assert.That(sample.Percent, Is.EqualTo(spline.SampleParameters[i]));
                if (closed && i == last)
                {
                    spline.GetSample(0, out var first);
                    Assert.That(sample.Position, Is.EqualTo(first.Position));
                    Assert.That(sample.Up, Is.EqualTo(first.Up));
                    Assert.That(sample.Percent, Is.EqualTo(1.0));
                    continue;
                }
                var exact = IsJoint(spline, i, out var point) ? spline.EvaluateAtPoint(point) : spline.Evaluate(sample.Percent);
                var context = $"{type} {mode} closed={closed} sample={i}";
                Assert.That(math.distance(sample.Position, exact.Position), Is.LessThan(tolerance), context);
                Assert.That(math.distance(sample.Forward, exact.Forward), Is.LessThan(1e-3f), context);
                Assert.That(math.distance(sample.Up, exact.Up), Is.LessThan(1e-3f), context);
                Assert.That(sample.Size, Is.EqualTo(exact.Size).Within(1e-4f), context);
                Assert.That(sample.Color.r, Is.EqualTo(exact.Color.r).Within(1e-4f), context);
                Assert.That(spline.BakedSamples[i].Distance, Is.EqualTo(spline.GetDistance(sample.Percent)).Within(tolerance), context);
            }
            Assert.That(spline.BakedSamples[last].Distance, Is.EqualTo(spline.Length));
            Assert.That(spline.SampleParameters[last], Is.EqualTo(1.0));
        }

        [Test]
        public void SampleCountsFollowMode([Values] SplineType type, [Values(false, true)] bool closed)
        {
            using var owner = Create(TestSplines.RandomPoints(202, PointCount), type, closed, SampleMode.Parametric, false);
            var spline = owner;
            var segmentCount = spline.SegmentCount;
            Assert.That(spline.SampleRate, Is.EqualTo(10));
            Assert.That(spline.SampleCount, Is.EqualTo(segmentCount * 10 + 1));
            spline.SampleRate = 3;
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(segmentCount * 3 + 1));
            spline.SampleRate = 0;
            Assert.That(spline.SampleRate, Is.EqualTo(1));
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(segmentCount + 1));
            spline.SampleRate = 12;
            spline.SampleMode = SampleMode.Uniform;
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(segmentCount * 12 + 1));
            spline.SampleMode = SampleMode.Adaptive;
            spline.Rebuild();
            var starts = spline.SegmentSampleStarts;
            Assert.That(starts.Length, Is.EqualTo(segmentCount + 1));
            Assert.That(starts[0], Is.EqualTo(0));
            for (var s = 0; s < segmentCount; s++)
            {
                var count = starts[s + 1] - starts[s];
                Assert.That(count, Is.InRange(1, 12));
                Assert.That(count, Is.EqualTo(SampleBakerCount(spline, s, 12)));
            }
            Assert.That(spline.SampleCount, Is.EqualTo(starts[segmentCount] + 1));
        }

        static int SampleBakerCount(NativeSpline spline, int segment, int rate)
        {
            var c = spline.Segments[segment];
            var e0 = TestSplines.ToDouble(c.C1.xyz) / 3.0;
            var e1 = TestSplines.ToDouble(c.C1.xyz + c.C2.xyz) / 3.0;
            var e2 = TestSplines.ToDouble(c.C1.xyz) / 3.0 + TestSplines.ToDouble(c.C2.xyz) * (2.0 / 3.0) + TestSplines.ToDouble(c.C3.xyz);
            var angle = PolygonTurning(e0, e1, e2);
            return math.clamp((int)math.ceil(angle / math.radians(spline.AdaptiveAngle)), 1, rate);
        }

        static double PolygonTurning(double3 e0, double3 e1, double3 e2)
        {
            var scale = math.max(math.lengthsq(e0), math.max(math.lengthsq(e1), math.lengthsq(e2)));
            var threshold = math.max(scale * 1e-10, 1e-12);
            var edges = new List<double3>();
            if (math.lengthsq(e0) >= threshold) edges.Add(e0);
            if (math.lengthsq(e1) >= threshold) edges.Add(e1);
            if (math.lengthsq(e2) >= threshold) edges.Add(e2);
            var angle = 0.0;
            for (var i = 1; i < edges.Count; i++) angle += math.atan2(math.length(math.cross(edges[i - 1], edges[i])), math.dot(edges[i - 1], edges[i]));
            return angle;
        }

        [Test]
        public void ClosedSplineEndsWithFirstSample([Values] SampleMode mode, [Values] SplineType type)
        {
            using var spline = Create(TestSplines.RandomPoints(203, PointCount), type, true, mode, true);
            var samples = spline.BakedSamples;
            var last = spline.SampleCount - 1;
            Assert.That(samples[last].Position, Is.EqualTo(samples[0].Position));
            Assert.That(samples[last].Forward, Is.EqualTo(samples[0].Forward));
            Assert.That(spline.SampleUps[last], Is.EqualTo(spline.SampleUps[0]));
            Assert.That(samples[last].Distance, Is.EqualTo(spline.Length));
            Assert.That(samples[0].Distance, Is.EqualTo(0f));
            Assert.That(spline.SampleParameters[last], Is.EqualTo(1.0));
        }

        [Test]
        public void UniformSamplesAreEquallySpaced([Values] SplineType type, [Values(false, true)] bool closed)
        {
            using var owner = Create(TestSplines.RandomPoints(204, PointCount), type, closed, SampleMode.Uniform, false);
            var spline = owner;
            spline.SampleRate = 300;
            spline.Rebuild();
            var samples = spline.BakedSamples;
            var count = spline.SampleCount;
            var spacing = (double)spline.Length / (count - 1);
            var knots = spline.SegmentDistances;
            var smoothJoints = type == SplineType.CatmullRom || type == SplineType.BSpline;
            var errors = new List<double>();
            for (var i = 1; i < count; i++)
            {
                Assert.That(samples[i].Distance, Is.EqualTo(spacing * i).Within(2e-6 * spline.Length));
                Assert.That(spline.SampleParameters[i], Is.EqualTo(i / (double)(count - 1)).Within(1e-12));
                var crossesKnot = false;
                for (var k = 1; k < knots.Length - 1; k++) crossesKnot |= knots[k] > spacing * (i - 1) && knots[k] <= spacing * i;
                if (crossesKnot && !smoothJoints) continue;
                var chord = math.distance(samples[i - 1].Position, samples[i].Position);
                errors.Add(math.abs(chord - spacing) / spacing);
            }
            Debug.Log($"[accuracy] uniform-samples-{type}-{(closed ? "closed" : "open")} chord-vs-arc p50={Percentile(errors, 0.5):E2} max={Percentile(errors, 1.0):E2} n={errors.Count}");
            Assert.That(Percentile(errors, 0.99), Is.LessThan(5e-3));
            Assert.That(Percentile(errors, 1.0), Is.LessThan(5e-2));
        }

        [Test]
        public void AdaptiveUsesOneIntervalOnStraightSegments([Values(SplineType.CatmullRom, SplineType.Bezier, SplineType.Linear)] SplineType type)
        {
            var points = new ControlPoint[6];
            for (var i = 0; i < 4; i++) points[i] = new ControlPoint(new float3(2f * i, i, -i));
            points[4] = new ControlPoint(new float3(8f, 7f, 0f)) { TangentIn = new float3(-1f, -2f, 0f), TangentOut = new float3(1f, 2f, 0f) };
            points[5] = new ControlPoint(new float3(2f, 9f, 3f)) { TangentIn = new float3(3f, 0f, 1f) };
            using var owner = Create(points, type, false, SampleMode.Adaptive, false);
            var spline = owner;
            spline.SampleRate = 100;
            spline.Rebuild();
            var starts = spline.SegmentSampleStarts;
            var straight = type == SplineType.CatmullRom ? 1 : 3;
            for (var s = 0; s < straight; s++) Assert.That(starts[s + 1] - starts[s], Is.EqualTo(1), $"segment {s}");
            if (type == SplineType.Linear)
            {
                for (var s = 0; s < spline.SegmentCount; s++) Assert.That(starts[s + 1] - starts[s], Is.EqualTo(1));
                return;
            }
            var curved = starts[spline.SegmentCount] - starts[spline.SegmentCount - 1];
            Assert.That(curved, Is.GreaterThan(1));
            spline.AdaptiveAngle = 1f;
            spline.Rebuild();
            Assert.That(spline.SegmentSampleStarts[spline.SegmentCount] - spline.SegmentSampleStarts[spline.SegmentCount - 1], Is.GreaterThan(curved));
        }

        [Test]
        public void AdaptivePolylineStaysWithinAngleBound([Values(SplineType.CatmullRom, SplineType.Bezier, SplineType.BSpline)] SplineType type, [Values(2f, 5f, 15f)] float angle)
        {
            using var owner = Create(TestSplines.RandomPoints(205, PointCount), type, false, SampleMode.Adaptive, false);
            var spline = owner;
            spline.SampleRate = 1000;
            spline.AdaptiveAngle = angle;
            spline.Rebuild();
            var starts = spline.SegmentSampleStarts;
            var samples = spline.BakedSamples;
            var ratios = new List<double>();
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var c = spline.Segments[s];
                var count = starts[s + 1] - starts[s];
                var segmentTurning = PolygonTurning(Derivative(c, 0.0) / 3.0, Middle(c), Derivative(c, 1.0) / 3.0);
                for (var k = 0; k < count; k++)
                {
                    var u0 = k / (double)count;
                    var u1 = (k + 1) / (double)count;
                    var h = u1 - u0;
                    var b1 = Point(c, u0) + h / 3.0 * Derivative(c, u0);
                    var b2 = Point(c, u1) - h / 3.0 * Derivative(c, u1);
                    var pieceTurning = PolygonTurning(b1 - Point(c, u0), b2 - b1, Point(c, u1) - b2);
                    var a = TestSplines.ToDouble(samples[starts[s] + k].Position);
                    var b = TestSplines.ToDouble(samples[starts[s] + k + 1].Position);
                    var pieceLength = (double)samples[starts[s] + k + 1].Distance - samples[starts[s] + k].Distance;
                    var bound = 0.5 * pieceLength * math.sin(math.min(pieceTurning, math.PI_DBL * 0.5)) + 1e-5 * spline.Length;
                    var deviation = 0.0;
                    for (var j = 1; j < 16; j++)
                    {
                        var p = Point(c, math.lerp(u0, u1, j / 16.0));
                        deviation = math.max(deviation, DistanceToSegment(p, a, b));
                    }
                    Assert.That(deviation, Is.LessThanOrEqualTo(bound), $"segment {s} piece {k}");
                    var angleBound = 0.5 * pieceLength * math.sin(math.radians((double)angle));
                    if (angleBound > 0.0) ratios.Add(deviation / angleBound);
                }
                Assert.That(count, Is.EqualTo(math.max(1, (int)math.ceil(segmentTurning / math.radians((double)angle)))).Within(1), $"segment {s}");
            }
            Debug.Log($"[accuracy] adaptive-{type}-{angle}deg deviation/(L/2·sin(angle)) p50={Percentile(ratios, 0.5):E2} max={Percentile(ratios, 1.0):E2} n={ratios.Count}");
        }

        static double3 Middle(in CubicSegment c)
        {
            return (TestSplines.ToDouble(c.C1.xyz) + TestSplines.ToDouble(c.C2.xyz)) / 3.0;
        }

        static double3 Point(in CubicSegment c, double u)
        {
            return TestSplines.ToDouble(c.C0.xyz) + u * (TestSplines.ToDouble(c.C1.xyz) + u * (TestSplines.ToDouble(c.C2.xyz) + u * TestSplines.ToDouble(c.C3.xyz)));
        }

        static double3 Derivative(in CubicSegment c, double u)
        {
            return TestSplines.ToDouble(c.C1.xyz) + u * (2.0 * TestSplines.ToDouble(c.C2.xyz) + 3.0 * u * TestSplines.ToDouble(c.C3.xyz));
        }

        static double DistanceToSegment(double3 p, double3 a, double3 b)
        {
            var ab = b - a;
            var lengthSq = math.lengthsq(ab);
            var w = lengthSq > 0.0 ? math.saturate(math.dot(p - a, ab) / lengthSq) : 0.0;
            return math.distance(p, a + w * ab);
        }

        [Test]
        public void PartialRebuildEqualsFullRebuild([Values] SplineType type, [Values(false, true)] bool closed, [Values] SampleMode mode, [Values(0, 5, 6)] int moved, [Values(false, true)] bool transformed)
        {
            var points = TestSplines.RandomPoints(206, PointCount);
            using var owner = Create(points, type, closed, mode, transformed);
            var partial = owner;
            var changed = points[moved];
            changed.Position += new float3(0.05f, -0.03f, 0.02f);
            partial.SetPoint(moved, changed);
            partial.Rebuild();
            var far = points[3];
            far.Size += 0.5f;
            partial.SetPoint(3, far);
            partial.Rebuild();
            points[moved] = changed;
            points[3] = far;
            using var full = Create(points, type, closed, mode, transformed);
            Assert.That(BitEqual(partial.Segments, full.Segments), Is.True, "segments");
            Assert.That(BitEqual(partial.SegmentSampleStarts, full.SegmentSampleStarts), Is.True, "starts");
            Assert.That(BitEqual(partial.BakedSamples, full.BakedSamples), Is.True, "samples");
            Assert.That(BitEqual(partial.SampleUps, full.SampleUps), Is.True, "ups");
            Assert.That(BitEqual(partial.SampleColors, full.SampleColors), Is.True, "colors");
            Assert.That(BitEqual(partial.SampleParameters, full.SampleParameters), Is.True, "parameters");
        }

        [Test]
        public void AdaptiveCountChangeShiftsLaterSamples([Values] SplineType type, [Values(false, true)] bool closed, [Values(0, 4, 8)] int moved, [Values(false, true)] bool transformed)
        {
            var points = new ControlPoint[9];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i, 0f, 0f)) { TangentIn = new float3(-0.3f, 0f, 0f), TangentOut = new float3(0.3f, 0f, 0f) };
            using var owner = Create(points, type, closed, SampleMode.Adaptive, transformed);
            var partial = owner;
            var countBefore = partial.SampleCount;
            for (var step = 0; step < 3; step++)
            {
                var changed = points[moved];
                changed.Position += step == 1 ? new float3(0f, -4f, 1f) : new float3(0.5f, 3f, -2f);
                partial.SetPoint(moved, changed);
                partial.Rebuild();
                points[moved] = changed;
                using var full = Create(points, type, closed, SampleMode.Adaptive, transformed);
                Assert.That(BitEqual(partial.SegmentSampleStarts, full.SegmentSampleStarts), Is.True, $"starts step {step}");
                Assert.That(BitEqual(partial.BakedSamples, full.BakedSamples), Is.True, $"samples step {step}");
                Assert.That(BitEqual(partial.SampleUps, full.SampleUps), Is.True, $"ups step {step}");
                Assert.That(BitEqual(partial.SampleColors, full.SampleColors), Is.True, $"colors step {step}");
                Assert.That(BitEqual(partial.SampleParameters, full.SampleParameters), Is.True, $"parameters step {step}");
            }
            if (type != SplineType.Linear) Assert.That(partial.SampleCount, Is.Not.EqualTo(countBefore));
        }

        [Test]
        public void BakeSamplesOffKeepsNoSamples()
        {
            using var owner = Create(TestSplines.RandomPoints(207, PointCount), SplineType.CatmullRom, false, SampleMode.Parametric, false);
            var spline = owner;
            Assert.That(spline.SampleCount, Is.GreaterThan(0));
            spline.BakeSamples = false;
            Assert.That(spline.SampleCount, Is.EqualTo(0));
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(0));
            spline.SetPoint(2, TestSplines.RandomPoints(208, 1)[0]);
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(0));
            Assert.That(spline.BakedSamples.Length, Is.EqualTo(0));
            var cached = spline.EvaluateCached(0.37);
            var exact = spline.Evaluate(0.37);
            Assert.That(cached.Position, Is.EqualTo(exact.Position));
            spline.BakeSamples = true;
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.EqualTo(spline.SegmentCount * spline.SampleRate + 1));
        }

        [Test]
        public void EvaluateCachedErrorShrinksQuadratically([Values(SplineType.CatmullRom, SplineType.Bezier, SplineType.BSpline)] SplineType type, [Values] SampleMode mode)
        {
            using var owner = Create(TestSplines.RandomPoints(209, PointCount), type, true, mode, true);
            var spline = owner;
            var previousMedian = 0.0;
            var previousMax = 0.0;
            for (var rate = 4; rate <= 64; rate *= 2)
            {
                spline.SampleRate = rate;
                spline.Rebuild();
                var errors = new List<double>();
                for (var i = 0; i < 2000; i++)
                {
                    var t = (i + 0.5) / 2000.0;
                    var cached = spline.EvaluateCached(t);
                    var exact = spline.Evaluate(t);
                    errors.Add(math.distance(cached.Position, exact.Position) / spline.Length);
                    Assert.That(cached.Percent, Is.EqualTo(t));
                    Assert.That(math.length(cached.Forward), Is.EqualTo(1f).Within(1e-4f));
                    Assert.That(math.dot(cached.Forward, cached.Up), Is.EqualTo(0f).Within(1e-4f));
                }
                var median = Percentile(errors, 0.5);
                var max = Percentile(errors, 1.0);
                Debug.Log($"[accuracy] cached-{type}-{mode}-rate{rate} p50={median:E2} max={max:E2} n={errors.Count}");
                if (rate > 4 && mode != SampleMode.Adaptive) Assert.That(previousMedian / median, Is.InRange(3.0, 5.5), $"rate {rate} median");
                if (rate > 4 && mode == SampleMode.Parametric) Assert.That(previousMax / max, Is.InRange(3.0, 5.5), $"rate {rate} max");
                previousMedian = median;
                previousMax = max;
            }
        }

        [Test]
        public void EvaluateCachedHitsSamplesExactly([Values] SampleMode mode)
        {
            using var spline = Create(TestSplines.RandomPoints(210, PointCount), SplineType.CatmullRom, false, mode, true);
            var t = new double[spline.SampleCount];
            var batch = new CurveSample[spline.SampleCount];
            for (var i = 0; i < spline.SampleCount; i++) t[i] = spline.SampleParameters[i];
            spline.EvaluateCached(t, batch);
            for (var i = 0; i < spline.SampleCount; i++)
            {
                spline.GetSample(i, out var sample);
                var single = spline.EvaluateCached(t[i]);
                Assert.That(math.distance(single.Position, sample.Position), Is.LessThan(1e-4f), $"sample {i}");
                Assert.That(batch[i].Position, Is.EqualTo(single.Position));
            }
        }

        [Test]
        public void EvaluateUniformSpacesByArcLength([Values] SampleMode mode, [Values(false, true)] bool closed)
        {
            using var owner = Create(TestSplines.RandomPoints(211, PointCount), SplineType.CatmullRom, closed, mode, true);
            var spline = owner;
            var samples = new CurveSample[33];
            spline.EvaluateUniform(0.2, 0.9, samples);
            var start = spline.GetDistance(0.2);
            var end = spline.GetDistance(0.9);
            for (var i = 0; i < samples.Length; i++)
            {
                var expected = start + (end - start) * i / (samples.Length - 1);
                Assert.That(spline.GetDistance(samples[i].Percent), Is.EqualTo(expected).Within(1e-5 * spline.Length), $"sample {i}");
                Assert.That(math.distance(samples[i].Position, spline.EvaluatePosition(samples[i].Percent)), Is.LessThan(1e-4f));
            }
            spline.EvaluateUniform(0.0, 1.0, samples);
            Assert.That(math.distance(samples[0].Position, spline.EvaluatePosition(0.0)), Is.LessThan(1e-4f));
            Assert.That(math.distance(samples[32].Position, spline.EvaluatePosition(1.0)), Is.LessThan(1e-4f));
        }

        [Test]
        public void LerpBlendsSamples()
        {
            var a = new CurveSample { Position = float3.zero, Forward = new float3(1f, 0f, 0f), Up = new float3(0f, 1f, 0f), Size = 1f, Color = Color.black, Percent = 0.2 };
            var b = new CurveSample { Position = new float3(2f, 0f, 0f), Forward = new float3(0f, 0f, 1f), Up = new float3(0f, 1f, 0f), Size = 3f, Color = Color.white, Percent = 0.4 };
            var mid = CurveSample.Lerp(a, b, 0.5f);
            Assert.That(mid.Position, Is.EqualTo(new float3(1f, 0f, 0f)));
            Assert.That(math.distance(mid.Forward, math.normalize(new float3(1f, 0f, 1f))), Is.LessThan(1e-5f));
            Assert.That(math.distance(mid.Up, new float3(0f, 1f, 0f)), Is.LessThan(1e-5f));
            Assert.That(mid.Size, Is.EqualTo(2f));
            Assert.That(mid.Color.g, Is.EqualTo(0.5f));
            Assert.That(mid.Percent, Is.EqualTo(0.3).Within(1e-12));
            Assert.That(CurveSample.Lerp(a, b, 0f).Position, Is.EqualTo(a.Position));
            Assert.That(CurveSample.Lerp(a, b, 1f).Position, Is.EqualTo(b.Position));
        }

        [Test]
        public void FewPointsGiveConsistentSamples([Values(0, 1, 2)] int count, [Values] SampleMode mode)
        {
            using var owner = Create(TestSplines.RandomPoints(212, count), SplineType.CatmullRom, false, mode, false);
            var spline = owner;
            var expected = count < 2 ? 0 : mode == SampleMode.Adaptive ? 2 : spline.SampleRate + 1;
            Assert.That(spline.SampleCount, Is.EqualTo(expected));
            Assert.That(TestSplines.IsFinite(spline.EvaluateCached(0.5)), Is.True);
        }
    }
}
