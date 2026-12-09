using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class FrameModeTests
    {
        const float Tolerance = 1e-4f;
        const float InterpolatedTolerance = 1e-3f;
        const int ReferenceSteps = 2000;
        const int Grid = 32;
        const double NearCuspSpeedRatio = 0.05;

        static readonly SplineType[] CurvedTypes = { SplineType.CatmullRom, SplineType.Bezier, SplineType.BSpline };

        static NativeSpline Create(ControlPoint[] points, SplineType type, bool closed, FrameMode mode)
        {
            var spline = TestSplines.Create(points, type, closed);
            spline.FrameMode = mode;
            spline.Rebuild();
            return spline;
        }

        static double Percentile(List<double> values, double fraction)
        {
            values.Sort();
            return values.Count == 0 ? 0.0 : values[math.min((int)(fraction * values.Count), values.Count - 1)];
        }

        static bool BitEqual<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where T : unmanaged
        {
            return MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));
        }

        static double Parameter(int segment, double u, int segmentCount)
        {
            return u >= 1.0 ? (segment + 1) / (double)segmentCount - 1e-12 : (segment + u) / segmentCount;
        }

        static void AssertOrthonormal(in CurveSample sample, string context, float tolerance = Tolerance)
        {
            Assert.That(TestSplines.IsFinite(sample), Is.True, context);
            Assert.That(math.length(sample.Forward), Is.EqualTo(1f).Within(tolerance), context);
            Assert.That(math.length(sample.Up), Is.EqualTo(1f).Within(tolerance), context);
            Assert.That(math.dot(sample.Forward, sample.Up), Is.EqualTo(0f).Within(tolerance), context);
            Assert.That(math.length(sample.Right), Is.EqualTo(1f).Within(tolerance), context);
            Assert.That(math.dot(sample.Right, sample.Forward), Is.EqualTo(0f).Within(tolerance), context);
        }

        static double3 D(float3 value)
        {
            return TestSplines.ToDouble(value);
        }

        static double3 Velocity(in CubicSegment c, double u)
        {
            return D(c.C1.xyz) + u * (2.0 * D(c.C2.xyz) + 3.0 * u * D(c.C3.xyz));
        }

        static double3 Acceleration(in CubicSegment c, double u)
        {
            return 2.0 * D(c.C2.xyz) + 6.0 * u * D(c.C3.xyz);
        }

        static double3 Tangent(in CubicSegment c, double u)
        {
            return math.normalize(Velocity(c, u));
        }

        static double3 NormalDerivative(in CubicSegment c, double u, double3 normal)
        {
            var velocity = Velocity(c, u);
            var speed = math.length(velocity);
            var tangent = velocity / speed;
            var acceleration = Acceleration(c, u);
            var tangentRate = (acceleration - math.dot(acceleration, tangent) * tangent) / speed;
            return -math.dot(normal, tangentRate) * tangent;
        }

        static double3 Project(double3 normal, double3 tangent)
        {
            return math.normalize(normal - math.dot(normal, tangent) * tangent);
        }

        static double3 RungeKutta(in CubicSegment c, double3 normal, double from, double to, int steps)
        {
            var h = (to - from) / steps;
            for (var i = 0; i < steps; i++)
            {
                var u = from + i * h;
                var k1 = NormalDerivative(c, u, normal);
                var k2 = NormalDerivative(c, u + 0.5 * h, normal + 0.5 * h * k1);
                var k3 = NormalDerivative(c, u + 0.5 * h, normal + 0.5 * h * k2);
                var k4 = NormalDerivative(c, u + h, normal + h * k3);
                normal = Project(normal + h / 6.0 * (k1 + 2.0 * k2 + 2.0 * k3 + k4), Tangent(c, u + h));
            }
            return normal;
        }

        static double Angle(double3 a, double3 b)
        {
            return math.atan2(math.length(math.cross(a, b)), math.dot(a, b));
        }

        static double SignedAngle(double3 from, double3 to, double3 axis)
        {
            return math.atan2(math.dot(to, math.cross(axis, from)), math.dot(to, from));
        }

        static double Wrap(double angle)
        {
            return math.atan2(math.sin(angle), math.cos(angle));
        }

        static double3 Rotate(double3 normal, double3 axis, double angle)
        {
            return normal * math.cos(angle) + math.cross(axis, normal) * math.sin(angle);
        }

        static double3 MinimalRotation(double3 vector, double3 from, double3 to)
        {
            var axis = math.cross(from, to);
            var cos = math.dot(from, to);
            if (1.0 + cos < 1e-12) return vector;
            return vector * cos + math.cross(axis, vector) + axis * (math.dot(axis, vector) / (1.0 + cos));
        }

        static bool IsNearCusp(in CubicSegment c)
        {
            var min = double.MaxValue;
            var sum = 0.0;
            for (var i = 0; i <= 64; i++)
            {
                var speed = math.length(Velocity(c, i / 64.0));
                min = math.min(min, speed);
                sum += speed;
            }
            return min < NearCuspSpeedRatio * sum / 65.0;
        }

        static double Ease(float[] table, double x)
        {
            if (table == null || table.Length < 2) return x;
            var scaled = math.saturate(x) * (table.Length - 1);
            var index = math.min((int)scaled, table.Length - 2);
            return math.lerp(table[index], table[index + 1], scaled - index);
        }

        static double3[,] GlobalReference(NativeSpline spline, float[] ease)
        {
            var segmentCount = spline.SegmentCount;
            var ups = new double3[segmentCount, Grid + 1];
            var segments = spline.Segments;
            var attributes = spline.Attributes;
            var normal = double3.zero;
            var roll = 0.0;
            var previousTangent = double3.zero;
            var transported = new double3[Grid + 1];
            for (var s = 0; s < segmentCount; s++)
            {
                var c = segments[s];
                var startTangent = Tangent(c, 0.0);
                var startTarget = Project(D(attributes[s].StartNormal), startTangent);
                normal = s == 0 ? startTarget : Project(MinimalRotation(normal, previousTangent, startTangent), startTangent);
                var startRoll = roll + Wrap(SignedAngle(normal, startTarget, startTangent) - roll);
                transported[0] = normal;
                for (var j = 1; j <= Grid; j++) transported[j] = RungeKutta(c, transported[j - 1], (j - 1) / (double)Grid, j / (double)Grid, ReferenceSteps / Grid);
                var endTangent = Tangent(c, 1.0);
                var endTarget = Project(D(attributes[s].EndNormal), endTangent);
                var endRoll = startRoll + Wrap(SignedAngle(transported[Grid], endTarget, endTangent) - startRoll);
                for (var j = 0; j <= Grid; j++)
                {
                    var u = j / (double)Grid;
                    ups[s, j] = Rotate(transported[j], Tangent(c, u), startRoll + Ease(ease, u) * (endRoll - startRoll));
                }
                normal = transported[Grid];
                roll = endRoll;
                previousTangent = endTangent;
            }
            return ups;
        }

        [Test]
        public void ReferenceIntegratorConverges()
        {
            using var spline = Create(TestSplines.RandomPoints(301, 9), SplineType.Bezier, false, FrameMode.MinimalTwist);
            var errors = new List<double>();
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var c = spline.Segments[s];
                var start = Project(new double3(0.3, 0.8, -0.5), Tangent(c, 0.0));
                errors.Add(Angle(RungeKutta(c, start, 0.0, 1.0, ReferenceSteps / 2), RungeKutta(c, start, 0.0, 1.0, ReferenceSteps)));
            }
            Debug.Log($"[accuracy] frame-reference-rk4 {ReferenceSteps / 2} vs {ReferenceSteps} steps p50={Percentile(errors, 0.5):E2} max={Percentile(errors, 1.0):E2} rad n={errors.Count}");
            Assert.That(Percentile(errors, 1.0), Is.LessThan(1e-6));
        }

        [Test]
        public void TransportMatchesRungeKutta()
        {
            var smooth = new List<double>();
            var nearCusp = new List<double>();
            foreach (var type in CurvedTypes)
            {
                for (var closed = 0; closed < 2; closed++)
                {
                    using var owner = Create(TestSplines.RandomPoints(302, 12), type, closed == 1, FrameMode.MinimalTwist);
                    var spline = owner;
                    spline.SetNormalEase(new[] { 0f, 0f });
                    spline.Rebuild();
                    var segmentCount = spline.SegmentCount;
                    for (var s = 0; s < segmentCount; s++)
                    {
                        var c = spline.Segments[s];
                        var errors = IsNearCusp(c) ? nearCusp : smooth;
                        var reference = D(spline.Evaluate(Parameter(s, 0.0, segmentCount)).Up);
                        for (var j = 1; j <= Grid; j++)
                        {
                            reference = RungeKutta(c, reference, (j - 1) / (double)Grid, j / (double)Grid, ReferenceSteps / Grid);
                            errors.Add(Angle(D(spline.Evaluate(Parameter(s, j / (double)Grid, segmentCount)).Up), reference));
                        }
                    }
                }
            }
            Debug.Log($"[accuracy] frame-transport-vs-rk4 (CatmullRom, Bezier, BSpline; open and closed) p50={Percentile(smooth, 0.5):E2} p99={Percentile(smooth, 0.99):E2} max={Percentile(smooth, 1.0):E2} rad n={smooth.Count}; near-cusp segments n={nearCusp.Count}");
            Assert.That(Percentile(smooth, 0.5), Is.LessThan(1e-4));
            Assert.That(Percentile(smooth, 1.0), Is.LessThan(1e-3));
            Assert.That(Percentile(nearCusp, 1.0), Is.LessThan(5e-2));
        }

        [Test]
        public void TransportNearCuspStaysClose()
        {
            var line = "[accuracy] frame-transport-near-cusp max error by lift:";
            foreach (var lift in new[] { 0.2f, 0.05f, 0.01f })
            {
                var points = new[]
                {
                    new ControlPoint(new float3(0f, 0f, 0f)) { TangentOut = new float3(3f, 3f, lift), Normal = new float3(0f, 0f, 1f) },
                    new ControlPoint(new float3(3f, 0f, 0f)) { TangentIn = new float3(-3f, 3f, 0f), Normal = new float3(0f, 0f, 1f) }
                };
                using var owner = Create(points, SplineType.Bezier, false, FrameMode.MinimalTwist);
                var spline = owner;
                spline.SetNormalEase(new[] { 0f, 0f });
                spline.Rebuild();
                var c = spline.Segments[0];
                var start = D(spline.Evaluate(0.0).Up);
                var errors = new List<double>();
                var reference = start;
                for (var j = 1; j <= Grid; j++)
                {
                    reference = RungeKutta(c, reference, (j - 1) / (double)Grid, j / (double)Grid, ReferenceSteps / Grid);
                    errors.Add(Angle(D(spline.Evaluate(Parameter(0, j / (double)Grid, 1)).Up), reference));
                }
                var convergence = Angle(RungeKutta(c, start, 0.0, 1.0, ReferenceSteps / 2), RungeKutta(c, start, 0.0, 1.0, ReferenceSteps));
                line += $" {lift}: {Percentile(errors, 1.0):E2} rad (rk4 self-check {convergence:E2});";
                Assert.That(IsNearCusp(c), Is.True);
                Assert.That(Percentile(errors, 1.0), Is.LessThan(0.1));
            }
            Debug.Log(line);
        }

        [Test]
        public void MatchesGlobalReference()
        {
            var worstMedian = 0.0;
            var worst = 0.0;
            var count = 0;
            foreach (SplineType type in Enum.GetValues(typeof(SplineType)))
            {
                for (var variant = 0; variant < 4; variant++)
                {
                    var closed = (variant & 1) == 1;
                    var eased = (variant & 2) == 2;
                    using var owner = Create(TestSplines.RandomPoints(303, 10), type, closed, FrameMode.MinimalTwist);
                    var spline = owner;
                    float[] ease = null;
                    if (eased)
                    {
                        ease = new float[33];
                        for (var i = 0; i < ease.Length; i++) ease[i] = math.smoothstep(0f, 1f, i / 32f);
                        spline.SetNormalEase(ease);
                        spline.Rebuild();
                    }
                    var reference = GlobalReference(spline, ease);
                    var errors = new List<double>();
                    var segmentCount = spline.SegmentCount;
                    for (var s = 0; s < segmentCount; s++)
                    {
                        for (var j = 0; j <= Grid; j++) errors.Add(Angle(D(spline.Evaluate(Parameter(s, j / (double)Grid, segmentCount)).Up), reference[s, j]));
                    }
                    var context = $"{type} closed={closed} eased={eased}";
                    Assert.That(Percentile(errors, 0.5), Is.LessThan(1e-4), context);
                    Assert.That(Percentile(errors, 1.0), Is.LessThan(2e-3), context);
                    worstMedian = math.max(worstMedian, Percentile(errors, 0.5));
                    worst = math.max(worst, Percentile(errors, 1.0));
                    count += errors.Count;
                }
            }
            Debug.Log($"[accuracy] frame-vs-global-reference (4 types, open/closed, linear/smoothstep ease) worst p50={worstMedian:E2} max={worst:E2} rad n={count}");
        }

        static IEnumerable<ControlPoint[]> DegeneratePointSets()
        {
            yield return TestSplines.RandomPoints(304, 9);
            yield return new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)),
                new ControlPoint(new float3(0f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(1f, 0f, 0f)),
                new ControlPoint(new float3(2f, 1f, 0f))
            };
            yield return new[] { new ControlPoint(new float3(3f)), new ControlPoint(new float3(3f)), new ControlPoint(new float3(3f)) };
            var straight = new ControlPoint[4];
            for (var i = 0; i < straight.Length; i++) straight[i] = new ControlPoint(new float3(0f, 0f, i)) { Normal = new float3(0f, 0f, 1f), TangentIn = new float3(0f, 0f, -0.3f), TangentOut = new float3(0f, 0f, 0.3f) };
            yield return straight;
            var zero = TestSplines.RandomPoints(305, 5);
            for (var i = 0; i < zero.Length; i++) zero[i].Normal = float3.zero;
            yield return zero;
            yield return new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)) { Normal = new float3(0f, 1f, 0f) },
                new ControlPoint(new float3(2f, 0f, 0f)) { Normal = new float3(0f, 0f, 1f) },
                new ControlPoint(new float3(0f, 0f, 0f)) { Normal = new float3(0f, -1f, 0f) },
                new ControlPoint(new float3(2f, 0f, 0f)) { Normal = new float3(0f, 1f, 1f) }
            };
            yield return new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)) { TangentOut = new float3(1f, 1f, 0f), Normal = new float3(0f, 0f, 1f) },
                new ControlPoint(new float3(1f, 0f, 0f)) { TangentIn = new float3(-1f, 1f, 0f), TangentOut = new float3(1f, -1f, 0.5f), Normal = new float3(1f, 0f, 1f) },
                new ControlPoint(new float3(2f, 1f, 1f)) { TangentIn = new float3(-0.5f, 0f, 0f), Normal = new float3(0f, 1f, 0f) }
            };
        }

        [Test]
        public void FramesAreOrthonormal([Values] FrameMode mode, [Values] SplineType type, [Values(false, true)] bool closed, [Values(false, true)] bool transformed)
        {
            var set = 0;
            foreach (var points in DegeneratePointSets())
            {
                for (var average = 0; average < (type == SplineType.Linear ? 2 : 1); average++)
                {
                    using var owner = Create(points, type, closed, mode);
                    var spline = owner;
                    spline.LinearAverageDirection = average == 1;
                    if (transformed) spline.SetTransform(TestSplines.Matrix(1));
                    spline.Rebuild();
                    var context = $"{mode} {type} closed={closed} set={set} average={average}";
                    var tolerance = mode == FrameMode.Interpolated ? InterpolatedTolerance : Tolerance;
                    for (var i = 0; i <= 256; i++)
                    {
                        var t = i / 256.0;
                        AssertOrthonormal(spline.Evaluate(t), $"{context} t={t}", tolerance);
                        AssertOrthonormal(spline.EvaluateCached(t), $"{context} cached t={t}", tolerance);
                    }
                    for (var i = 0; i < spline.SampleCount; i++)
                    {
                        spline.GetSample(i, out var sample);
                        AssertOrthonormal(sample, $"{context} sample={i}", tolerance);
                    }
                    for (var i = -1; i <= spline.PointCount; i++) AssertOrthonormal(spline.EvaluateAtPoint(i), $"{context} point={i}", tolerance);
                }
                set++;
            }
        }

        [Test]
        public void FewPointsGiveFiniteFrames([Values(0, 1, 2)] int count, [Values] SplineType type, [Values(false, true)] bool closed)
        {
            using var spline = Create(TestSplines.RandomPoints(306, count), type, closed, FrameMode.MinimalTwist);
            for (var i = 0; i <= 16; i++) AssertOrthonormal(spline.Evaluate(i / 16.0), $"{count} points");
            AssertOrthonormal(spline.EvaluateAtPoint(0), "point");
        }

        [Test]
        public void EvaluateBeforeRebuildIsSafe([Values] SplineType type, [Values(false, true)] bool transformed)
        {
            using var owner = Create(TestSplines.RandomPoints(316, 6), type, false, FrameMode.Interpolated);
            var spline = owner;
            if (transformed)
            {
                spline.SetTransform(TestSplines.Matrix(1));
                spline.Rebuild();
            }
            spline.FrameMode = FrameMode.MinimalTwist;
            for (var i = 0; i <= 16; i++) AssertOrthonormal(spline.Evaluate(i / 16.0), $"mode set t={i}");
            spline.Is2D = true;
            spline.Rebuild();
            spline.Is2D = false;
            for (var i = 0; i <= 16; i++) AssertOrthonormal(spline.Evaluate(i / 16.0), $"2D cleared t={i}");
            spline.Rebuild();
            for (var i = 0; i <= 16; i++) AssertOrthonormal(spline.Evaluate(i / 16.0), $"rebuilt t={i}");
        }

        [Test]
        public void UpMatchesAuthoredNormalAtPoints([Values] SplineType type, [Values(false, true)] bool closed, [Values(false, true)] bool transformed)
        {
            var points = TestSplines.RandomPoints(307, 11);
            using var twistOwner = Create(points, type, closed, FrameMode.MinimalTwist);
            using var interpolatedOwner = Create(points, type, closed, FrameMode.Interpolated);
            var twist = twistOwner;
            var interpolated = interpolatedOwner;
            if (transformed)
            {
                twist.SetTransform(TestSplines.Matrix(0));
                interpolated.SetTransform(TestSplines.Matrix(0));
                twist.Rebuild();
                interpolated.Rebuild();
            }
            var errors = new List<double>();
            var segmentCount = twist.SegmentCount;
            for (var s = 0; s < segmentCount; s++)
            {
                foreach (var u in new[] { 0.0, 1.0 })
                {
                    var t = Parameter(s, u, segmentCount);
                    var actual = twist.Evaluate(t);
                    var expected = interpolated.Evaluate(t);
                    Assert.That(actual.Forward, Is.EqualTo(expected.Forward));
                    errors.Add(Angle(D(actual.Up), D(expected.Up)));
                }
            }
            for (var i = 0; i < points.Length; i++) errors.Add(Angle(D(twist.EvaluateAtPoint(i).Up), D(interpolated.EvaluateAtPoint(i).Up)));
            Assert.That(Percentile(errors, 1.0), Is.LessThan(2e-4));
        }

        [Test]
        public void ClosedFrameIsContinuousAtWrap([Values(SplineType.CatmullRom, SplineType.BSpline, SplineType.Bezier)] SplineType type, [Values(false, true)] bool transformed)
        {
            var points = TestSplines.RandomPoints(308, 8);
            for (var i = 0; i < points.Length; i++) points[i].TangentIn = -points[i].TangentOut;
            using var owner = Create(points, type, true, FrameMode.MinimalTwist);
            var spline = owner;
            if (transformed) spline.SetTransform(TestSplines.Matrix(1));
            spline.Rebuild();
            var start = spline.Evaluate(0.0);
            var end = spline.Evaluate(1.0);
            Assert.That(math.distance(start.Forward, end.Forward), Is.LessThan(Tolerance));
            Assert.That(math.distance(start.Up, end.Up), Is.LessThan(Tolerance));
            Assert.That(math.distance(spline.Evaluate(1e-7).Up, spline.Evaluate(1.0 - 1e-7).Up), Is.LessThan(1e-3f));
            var last = spline.SampleCount - 1;
            Assert.That(spline.SampleUps[last], Is.EqualTo(spline.SampleUps[0]));
        }

        [Test]
        public void PlanarCurveKeepsPlaneNormal([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(309, 9);
            var planeNormal = new float3(0f, 0f, 1f);
            for (var i = 0; i < points.Length; i++)
            {
                points[i].Position.z = 0f;
                points[i].TangentIn.z = 0f;
                points[i].TangentOut.z = 0f;
                points[i].Normal = planeNormal;
            }
            using var spline = Create(points, type, closed, FrameMode.MinimalTwist);
            var worst = 0.0;
            for (var i = 0; i <= 1024; i++) worst = math.max(worst, Angle(D(spline.Evaluate(i / 1024.0).Up), D(planeNormal)));
            Assert.That(worst, Is.LessThan(1e-5));
        }

        [Test]
        public void HelixFollowsAnalyticTwistRate()
        {
            const double radius = 2.0;
            const double rise = 0.5;
            const int perTurn = 16;
            const int turns = 4;
            var points = new ControlPoint[perTurn * turns + 1];
            for (var i = 0; i < points.Length; i++)
            {
                var phi = 2.0 * math.PI_DBL * i / perTurn;
                points[i] = new ControlPoint(new float3((float)(radius * math.cos(phi)), (float)(radius * math.sin(phi)), (float)(rise * phi))) { Normal = new float3(0f, 0f, 1f) };
            }
            using var owner = Create(points, SplineType.CatmullRom, false, FrameMode.MinimalTwist);
            var spline = owner;
            var segmentCount = spline.SegmentCount;
            var torsion = rise / (radius * radius + rise * rise);
            var reference = new double3[segmentCount + 1];
            reference[0] = Project(D(points[0].Normal), Tangent(spline.Segments[0], 0.0));
            var distances = new double[segmentCount + 1];
            for (var s = 0; s < segmentCount; s++)
            {
                var c = spline.Segments[s];
                reference[s + 1] = RungeKutta(c, reference[s], 0.0, 1.0, ReferenceSteps);
                distances[s + 1] = distances[s] + spline.Arcs[s].Length;
            }
            var first = perTurn;
            var last = perTurn * (turns - 1);
            var referenceRate = Unwrapped(FrenetAngle(reference[last], D(points[last].Position), Tangent(spline.Segments[last], 0.0)) - FrenetAngle(reference[first], D(points[first].Position), Tangent(spline.Segments[first], 0.0)), -torsion * (distances[last] - distances[first])) / (distances[last] - distances[first]);
            spline.SetNormalEase(new[] { 0f, 0f });
            spline.Rebuild();
            var runtimeTurn = 0.0;
            for (var s = first; s < last; s++)
            {
                var start = spline.Evaluate(Parameter(s, 0.0, segmentCount));
                var end = spline.Evaluate(Parameter(s, 1.0, segmentCount));
                runtimeTurn += Wrap(FrenetAngle(D(end.Up), D(end.Position), D(end.Forward)) - FrenetAngle(D(start.Up), D(start.Position), D(start.Forward)));
            }
            var runtimeRate = runtimeTurn / (distances[last] - distances[first]);
            spline.SetNormalEase(ReadOnlySpan<float>.Empty);
            for (var i = 0; i <= segmentCount; i++) points[i].Normal = (float3)reference[i];
            spline.SetPoints(points);
            spline.Rebuild();
            var errors = new List<double>();
            for (var s = 0; s < segmentCount; s++)
            {
                var c = spline.Segments[s];
                var expected = reference[s];
                for (var j = 1; j <= Grid; j++)
                {
                    expected = RungeKutta(c, expected, (j - 1) / (double)Grid, j / (double)Grid, ReferenceSteps / Grid);
                    errors.Add(Angle(D(spline.Evaluate(Parameter(s, j / (double)Grid, segmentCount)).Up), expected));
                }
            }
            Debug.Log($"[accuracy] frame-helix twist rate analytic={-torsion:F6} rk4={referenceRate:F6} runtime-transport={runtimeRate:F6} rad/unit; up with RK4-authored normals vs rk4 p50={Percentile(errors, 0.5):E2} max={Percentile(errors, 1.0):E2} rad n={errors.Count}");
            Assert.That(referenceRate, Is.EqualTo(-torsion).Within(0.01 * torsion));
            Assert.That(runtimeRate, Is.EqualTo(referenceRate).Within(1e-4 * torsion));
            Assert.That(Percentile(errors, 1.0), Is.LessThan(1e-4));
        }

        static double FrenetAngle(double3 normal, double3 position, double3 tangent)
        {
            var principal = Project(-math.normalize(new double3(position.x, position.y, 0.0)), tangent);
            return SignedAngle(principal, normal, tangent);
        }

        static double Unwrapped(double angle, double near)
        {
            return near + Wrap(angle - near);
        }

        static double SegmentTwist(NativeSpline spline, int segment, int steps)
        {
            var segmentCount = spline.SegmentCount;
            var total = 0.0;
            var previous = spline.Evaluate(Parameter(segment, 0.0, segmentCount));
            for (var j = 1; j <= steps; j++)
            {
                var sample = spline.Evaluate(Parameter(segment, j / (double)steps, segmentCount));
                var carried = MinimalRotation(D(previous.Up), D(previous.Forward), D(sample.Forward));
                total += math.abs(SignedAngle(carried, D(sample.Up), D(sample.Forward)));
                previous = sample;
            }
            return total;
        }

        [Test]
        public void MinimalTwistTwistsLessThanInterpolated()
        {
            var line = "[accuracy] frame-total-twist rad, minimal-twist/interpolated:";
            foreach (SplineType type in Enum.GetValues(typeof(SplineType)))
            {
                for (var closed = 0; closed < 2; closed++)
                {
                    var points = TestSplines.RandomPoints(310, 12);
                    using var twist = Create(points, type, closed == 1, FrameMode.MinimalTwist);
                    using var interpolated = Create(points, type, closed == 1, FrameMode.Interpolated);
                    var twistTotal = 0.0;
                    var interpolatedTotal = 0.0;
                    for (var s = 0; s < twist.SegmentCount; s++)
                    {
                        var minimal = SegmentTwist(twist, s, 256);
                        var blended = SegmentTwist(interpolated, s, 256);
                        Assert.That(minimal, Is.LessThanOrEqualTo(blended + 1e-2), $"{type} closed={closed} segment {s}");
                        twistTotal += minimal;
                        interpolatedTotal += blended;
                    }
                    Assert.That(twistTotal, Is.LessThanOrEqualTo(interpolatedTotal + 1e-3), $"{type} closed={closed}");
                    line += $" {type}{(closed == 1 ? "-closed" : "")} {twistTotal:F2}/{interpolatedTotal:F2};";
                }
            }
            Debug.Log(line);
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
            using var owner = Create(TestSplines.RandomPoints(311, 7), type, closed, FrameMode.MinimalTwist);
            var spline = owner;
            spline.SampleMode = mode;
            if (transformed) spline.SetTransform(TestSplines.Matrix(1));
            spline.Rebuild();
            var last = spline.SampleCount - 1;
            for (var i = 0; i < spline.SampleCount; i++)
            {
                spline.GetSample(i, out var sample);
                if (closed && i == last) continue;
                var exact = IsJoint(spline, i, out var point) ? spline.EvaluateAtPoint(point) : spline.Evaluate(sample.Percent);
                Assert.That(math.distance(sample.Up, exact.Up), Is.LessThan(1e-4f), $"{type} {mode} closed={closed} sample={i}");
            }
        }

        [Test]
        public void PartialRebuildEqualsFullRebuild([Values] SplineType type, [Values(false, true)] bool closed, [Values] SampleMode mode, [Values(0, 3, 6)] int moved, [Values(false, true)] bool transformed)
        {
            var points = TestSplines.RandomPoints(312, 7);
            using var owner = Create(points, type, closed, FrameMode.MinimalTwist);
            var partial = owner;
            partial.SampleMode = mode;
            partial.LinearAverageDirection = type == SplineType.Linear;
            if (transformed) partial.SetTransform(TestSplines.Matrix(1));
            partial.Rebuild();
            var changed = points[moved];
            changed.Position += new float3(0.05f, -0.03f, 0.02f);
            changed.Normal = math.normalize(changed.Normal + new float3(0.3f, 0f, -0.2f));
            partial.SetPoint(moved, changed);
            partial.Rebuild();
            points[moved] = changed;
            using var fullOwner = Create(points, type, closed, FrameMode.MinimalTwist);
            var full = fullOwner;
            full.SampleMode = mode;
            full.LinearAverageDirection = type == SplineType.Linear;
            if (transformed) full.SetTransform(TestSplines.Matrix(1));
            full.Rebuild();
            Assert.That(BitEqual(partial.BakedSamples, full.BakedSamples), Is.True, "samples");
            Assert.That(BitEqual(partial.SampleUps, full.SampleUps), Is.True, "ups");
            for (var i = 0; i <= 64; i++)
            {
                var t = i / 64.0;
                Assert.That(partial.Evaluate(t).Up, Is.EqualTo(full.Evaluate(t).Up), $"t={t}");
            }
        }

        [Test]
        public void RigidTransformRotatesFrames([Values] SplineType type, [Values(false, true)] bool zeroNormals)
        {
            var points = TestSplines.RandomPoints(313, 8);
            if (zeroNormals)
            {
                for (var i = 0; i < points.Length; i++) points[i].Normal = float3.zero;
            }
            var rotation = quaternion.Euler(0.4f, -1.2f, 2.1f);
            using var local = Create(points, type, false, FrameMode.MinimalTwist);
            using var owner = Create(points, type, false, FrameMode.MinimalTwist);
            var moved = owner;
            moved.SetTransform(float4x4.TRS(new float3(5f, -3f, 2f), rotation, new float3(1f)));
            moved.Rebuild();
            for (var i = 0; i <= 200; i++)
            {
                var t = i / 200.0;
                Assert.That(math.distance(moved.Evaluate(t).Up, math.mul(rotation, local.Evaluate(t).Up)), Is.LessThan(Tolerance), $"t={t}");
            }
        }

        [Test]
        public void Is2DIgnoresFrameMode([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(314, 6);
            using var twistOwner = Create(points, type, closed, FrameMode.MinimalTwist);
            using var interpolatedOwner = Create(points, type, closed, FrameMode.Interpolated);
            var twist = twistOwner;
            var interpolated = interpolatedOwner;
            twist.Is2D = true;
            interpolated.Is2D = true;
            twist.Rebuild();
            interpolated.Rebuild();
            for (var i = 0; i <= 50; i++)
            {
                var sample = twist.Evaluate(i / 50.0);
                Assert.That(sample.Up, Is.EqualTo(new float3(0f, 0f, -1f)));
                Assert.That(sample.Forward, Is.EqualTo(interpolated.Evaluate(i / 50.0).Forward));
            }
            Assert.That(BitEqual(twist.SampleUps, interpolated.SampleUps), Is.True);
        }

        [Test]
        public void SwitchingBackRestoresInterpolated([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(315, 7);
            using var untouched = Create(points, type, closed, FrameMode.Interpolated);
            using var owner = Create(points, type, closed, FrameMode.MinimalTwist);
            var switched = owner;
            Assert.That(switched.FrameMode, Is.EqualTo(FrameMode.MinimalTwist));
            Assert.That(BitEqual(switched.SampleUps, untouched.SampleUps), Is.False);
            switched.FrameMode = FrameMode.Interpolated;
            Assert.That(switched.Rebuild(), Is.True);
            Assert.That(BitEqual(switched.BakedSamples, untouched.BakedSamples), Is.True);
            Assert.That(BitEqual(switched.SampleUps, untouched.SampleUps), Is.True);
            for (var i = 0; i <= 64; i++) Assert.That(switched.Evaluate(i / 64.0).Up, Is.EqualTo(untouched.Evaluate(i / 64.0).Up));
        }
    }
}
