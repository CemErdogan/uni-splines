using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class RebuildTests
    {
        static bool BitEqual<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where T : unmanaged
        {
            return MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));
        }

        [Test]
        public void PartialRebuildEqualsFullRebuild([Values] SplineType type, [Values(false, true)] bool closed, [Values(0, 1, 5, 10, 11)] int moved)
        {
            var points = TestSplines.RandomPoints(31, 12);
            using var partial = TestSplines.Create(points, type, closed);
            var versionBefore = partial.Version;
            var changed = TestSplines.RandomPoints(32, 1)[0];
            partial.SetPoint(moved, changed);
            Assert.That(partial.Rebuild(), Is.True);
            Assert.That(partial.Version, Is.EqualTo(versionBefore + 1));
            points[moved] = changed;
            using var full = TestSplines.Create(points, type, closed);
            Assert.That(BitEqual(partial.Segments, full.Segments), Is.True, "segments");
            Assert.That(BitEqual(partial.Attributes, full.Attributes), Is.True, "attributes");
            Assert.That(BitEqual(partial.Arcs, full.Arcs), Is.True, "arcs");
            Assert.That(BitEqual(partial.SegmentDistances, full.SegmentDistances), Is.True, "distances");
        }

        [Test]
        public void TwoMovedPointsEqualFullRebuild([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(33, 12);
            using var partial = TestSplines.Create(points, type, closed);
            var changed = TestSplines.RandomPoints(34, 2);
            partial.SetPoint(2, changed[0]);
            partial.SetPoint(4, changed[1]);
            partial.Rebuild();
            points[2] = changed[0];
            points[4] = changed[1];
            using var full = TestSplines.Create(points, type, closed);
            Assert.That(BitEqual(partial.Segments, full.Segments), Is.True);
            Assert.That(BitEqual(partial.Arcs, full.Arcs), Is.True);
            Assert.That(BitEqual(partial.SegmentDistances, full.SegmentDistances), Is.True);
        }

        [Test]
        public void SettingsAndPointCountRebuildEverything()
        {
            var points = TestSplines.RandomPoints(35, 8);
            using var owner = TestSplines.Create(points, SplineType.CatmullRom, false);
            var spline = owner;
            Assert.That(spline.Rebuild(), Is.False);
            spline.Type = SplineType.CatmullRom;
            Assert.That(spline.Rebuild(), Is.False);
            spline.Closed = true;
            Assert.That(spline.Rebuild(), Is.True);
            Assert.That(spline.SegmentCount, Is.EqualTo(8));
            spline.Type = SplineType.BSpline;
            spline.Rebuild();
            using var expected = TestSplines.Create(points, SplineType.BSpline, true);
            Assert.That(BitEqual(spline.Segments, expected.Segments), Is.True);
            spline.SetPoints(TestSplines.RandomPoints(36, 5));
            spline.Rebuild();
            Assert.That(spline.SegmentCount, Is.EqualTo(5));
        }

        [Test]
        public void SettingSamePointDoesNotDirty()
        {
            var points = TestSplines.RandomPoints(37, 5);
            using var spline = TestSplines.Create(points, SplineType.Bezier, false);
            spline.SetPoint(2, points[2]);
            Assert.That(spline.Rebuild(), Is.False);
        }

        [Test]
        public void QueriesBeforeRebuildStayInRange()
        {
            var points = TestSplines.RandomPoints(38, 6);
            using var owner = TestSplines.Create(points, SplineType.CatmullRom, false);
            var spline = owner;
            spline.SetPoints(TestSplines.RandomPoints(39, 2));
            spline.Closed = true;
            Assert.That(math.all(math.isfinite(spline.EvaluatePosition(0.99))), Is.True);
            Assert.That(TestSplines.IsFinite(spline.Evaluate(0.99)), Is.True);
        }
    }
}
