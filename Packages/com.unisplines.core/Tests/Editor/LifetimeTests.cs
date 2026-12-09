using NUnit.Framework;
using Unity.Collections;

namespace UniSplines.Tests
{
    public class LifetimeTests
    {
        [Test]
        public void CreateAndDisposeRepeatedly()
        {
            var points = TestSplines.RandomPoints(61, 50);
            for (var i = 0; i < 1000; i++)
            {
                var spline = new NativeSpline(Allocator.Persistent) { Type = (SplineType)(i % 4) };
                spline.SetPoints(points);
                spline.SetValueEase(new[] { 0f, 1f });
                spline.Rebuild();
                spline.Dispose();
                Assert.That(spline.IsCreated, Is.False);
            }
        }

        [Test]
        public void DoubleDisposeIsSafe()
        {
            var spline = new NativeSpline(Allocator.Persistent);
            Assert.That(spline.IsCreated, Is.True);
            spline.Dispose();
            spline.Dispose();
            Assert.That(spline.IsCreated, Is.False);
            Assert.That(default(NativeSpline).IsCreated, Is.False);
        }

        [Test]
        public void CopiesShareData()
        {
            using var spline = new NativeSpline(Allocator.Persistent);
            var copy = spline;
            copy.SetPoints(TestSplines.RandomPoints(62, 4));
            copy.Rebuild();
            Assert.That(spline.PointCount, Is.EqualTo(4));
            Assert.That(spline.SegmentCount, Is.EqualTo(3));
            Assert.That(spline.Version, Is.EqualTo(copy.Version));
        }
    }
}
