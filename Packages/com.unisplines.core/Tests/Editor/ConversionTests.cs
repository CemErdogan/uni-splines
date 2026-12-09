using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class ConversionTests
    {
        const int PointCount = 7;
        const int StepsPerSegment = 10;
        const float RelativeTolerance = 1e-5f;

        delegate double3 Reference(ControlPoint[] points, bool closed, int segment, double u);

        static void AssertMatches(SplineType type, bool closed, float alpha, Reference reference)
        {
            for (uint seed = 1; seed <= 5; seed++)
            {
                var points = TestSplines.RandomPoints(seed, PointCount);
                var tolerance = RelativeTolerance * TestSplines.Extent(points);
                using var spline = TestSplines.Create(points, type, closed, alpha);
                var segmentCount = spline.SegmentCount;
                Assert.That(segmentCount, Is.EqualTo(closed ? PointCount : PointCount - 1));
                for (var segment = 0; segment < segmentCount; segment++)
                {
                    for (var step = 0; step <= StepsPerSegment; step++)
                    {
                        var u = step / (double)StepsPerSegment;
                        var expected = reference(points, closed, segment, u);
                        var actual = TestSplines.ToDouble(spline.EvaluatePosition((segment + u) / segmentCount));
                        Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"{type} closed={closed} alpha={alpha} seed={seed} segment={segment} u={u}");
                    }
                }
            }
        }

        [Test]
        public void BezierMatchesDeCasteljau([Values(false, true)] bool closed)
        {
            AssertMatches(SplineType.Bezier, closed, 0f, (points, isClosed, segment, u) =>
            {
                var start = points[segment];
                var end = points[(segment + 1) % points.Length];
                var b0 = TestSplines.ToDouble(start.Position);
                var b3 = TestSplines.ToDouble(end.Position);
                return ReferenceCurves.DeCasteljau(b0, b0 + TestSplines.ToDouble(start.TangentOut), b3 + TestSplines.ToDouble(end.TangentIn), b3, u);
            });
        }

        [Test]
        public void CatmullRomMatchesBarryGoldman([Values(false, true)] bool closed, [Values(0f, 0.5f, 1f)] float alpha)
        {
            AssertMatches(SplineType.CatmullRom, closed, alpha, (points, isClosed, segment, u) =>
                ReferenceCurves.BarryGoldman(ReferenceCurves.ControlPosition(points, isClosed, segment - 1), ReferenceCurves.ControlPosition(points, isClosed, segment), ReferenceCurves.ControlPosition(points, isClosed, segment + 1), ReferenceCurves.ControlPosition(points, isClosed, segment + 2), alpha, u));
        }

        [Test]
        public void BSplineMatchesCoxDeBoor([Values(false, true)] bool closed)
        {
            AssertMatches(SplineType.BSpline, closed, 0f, (points, isClosed, segment, u) =>
            {
                var n = points.Length;
                var controls = new double3[isClosed ? n + 3 : n + 2];
                for (var i = 0; i < controls.Length; i++) controls[i] = ReferenceCurves.ControlPosition(points, isClosed, i - 1);
                return ReferenceCurves.CoxDeBoor(controls, segment + 3 + u);
            });
        }

        [Test]
        public void LinearMatchesLerp([Values(false, true)] bool closed)
        {
            AssertMatches(SplineType.Linear, closed, 0f, (points, isClosed, segment, u) =>
                math.lerp(ReferenceCurves.ControlPosition(points, isClosed, segment), ReferenceCurves.ControlPosition(points, isClosed, segment + 1), u));
        }

        [Test]
        public void InterpolatingTypesPassThroughPoints([Values(SplineType.CatmullRom, SplineType.Bezier, SplineType.Linear)] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(11, PointCount);
            var tolerance = RelativeTolerance * TestSplines.Extent(points);
            using var spline = TestSplines.Create(points, type, closed);
            for (var i = 0; i < PointCount; i++)
            {
                Assert.That(math.distance(spline.EvaluateAtPoint(i).Position, points[i].Position), Is.LessThan(tolerance));
                Assert.That(math.distance(spline.EvaluatePosition(i / (double)spline.SegmentCount), points[i].Position), Is.LessThan(tolerance));
            }
        }

        [Test]
        public void OpenBSplineHitsEndPoints()
        {
            var points = TestSplines.RandomPoints(12, PointCount);
            var tolerance = RelativeTolerance * TestSplines.Extent(points);
            using var spline = TestSplines.Create(points, SplineType.BSpline, false);
            Assert.That(math.distance(spline.EvaluatePosition(0.0), points[0].Position), Is.LessThan(tolerance));
            Assert.That(math.distance(spline.EvaluatePosition(1.0), points[PointCount - 1].Position), Is.LessThan(tolerance));
        }

        [Test]
        public void ForwardMatchesFiniteDifference([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(13, PointCount);
            using var spline = TestSplines.Create(points, type, closed);
            const double h = 1e-4;
            for (var segment = 0; segment < spline.SegmentCount; segment++)
            {
                for (var step = 1; step < 8; step++)
                {
                    var t = (segment + step / 8.0) / spline.SegmentCount;
                    var difference = spline.EvaluatePosition(t + h) - spline.EvaluatePosition(t - h);
                    if (math.length(difference) < 1e-4f) continue;
                    var forward = spline.Evaluate(t).Forward;
                    Assert.That(math.dot(forward, math.normalize(difference)), Is.GreaterThan(0.999f), $"{type} t={t}");
                }
            }
        }

        [Test]
        public void JointsAreC1([Values(SplineType.CatmullRom, SplineType.BSpline)] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(14, PointCount);
            using var spline = TestSplines.Create(points, type, closed, 0f);
            var segments = spline.Segments.ToArray();
            var first = closed ? 0 : 1;
            for (var i = first; i < segments.Length; i++)
            {
                var previous = segments[(i - 1 + segments.Length) % segments.Length];
                var endDerivative = (previous.C1 + 2f * previous.C2 + 3f * previous.C3).xyz;
                var startDerivative = segments[i].C1.xyz;
                Assert.That(math.distance(endDerivative, startDerivative), Is.LessThan(1e-4f * math.length(startDerivative) + 1e-5f), $"joint {i}");
            }
        }

        [Test]
        public void NonUniformCatmullRomJointsAreG1([Values(0.5f, 1f)] float alpha, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(15, PointCount);
            using var spline = TestSplines.Create(points, SplineType.CatmullRom, closed, alpha);
            var segments = spline.Segments.ToArray();
            var first = closed ? 0 : 1;
            for (var i = first; i < segments.Length; i++)
            {
                var previous = segments[(i - 1 + segments.Length) % segments.Length];
                var endDirection = math.normalize((previous.C1 + 2f * previous.C2 + 3f * previous.C3).xyz);
                var startDirection = math.normalize(segments[i].C1.xyz);
                Assert.That(math.dot(endDirection, startDirection), Is.GreaterThan(0.99999f), $"joint {i}");
            }
        }

        [Test]
        public void ClosedSplineWrapsAndOpenSplineClamps([Values] SplineType type)
        {
            var points = TestSplines.RandomPoints(16, PointCount);
            using var closed = TestSplines.Create(points, type, true);
            Assert.That(math.distance(closed.EvaluatePosition(0.0), closed.EvaluatePosition(1.0)), Is.LessThan(1e-5f));
            Assert.That(math.distance(closed.EvaluatePosition(0.25), closed.EvaluatePosition(1.25)), Is.LessThan(1e-4f));
            Assert.That(math.distance(closed.EvaluatePosition(0.75), closed.EvaluatePosition(-0.25)), Is.LessThan(1e-4f));
            using var open = TestSplines.Create(points, type, false);
            Assert.That(open.EvaluatePosition(-0.5), Is.EqualTo(open.EvaluatePosition(0.0)));
            Assert.That(open.EvaluatePosition(1.5), Is.EqualTo(open.EvaluatePosition(1.0)));
            Assert.That(open.Evaluate(-0.5).Percent, Is.EqualTo(0.0));
            Assert.That(open.Evaluate(1.5).Percent, Is.EqualTo(1.0));
        }
    }
}
