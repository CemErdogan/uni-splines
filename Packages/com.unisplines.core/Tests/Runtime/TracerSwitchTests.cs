using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class TracerSwitchTests : TracerTestBase
    {
        [Test]
        public void SwitchSplineReportsWhetherTheSwitchHappened()
        {
            var main = CreateSpline(Line(5, 5f), false, SplineType.Linear);
            var branch = CreateSpline(new[] { new ControlPoint(new float3(10f, 0f, -10f)), new ControlPoint(new float3(10f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 10f)) }, false, SplineType.Linear);
            var follower = CreateFollower(main, 0f);
            follower.SetPercent(0.5);
            Step();
            var wrongFrom = new SplineNode.Connection { Spline = branch, PointIndex = 1 };
            var to = new SplineNode.Connection { Spline = branch, PointIndex = 1 };
            Assert.That(follower.SwitchSpline(wrongFrom, to), Is.False);
            Assert.That(follower.Spline, Is.SameAs(main));
            Assert.That(follower.SwitchSpline(new SplineNode.Connection { Spline = main, PointIndex = 2 }, default), Is.False);
            Assert.That(follower.Spline, Is.SameAs(main));
            Assert.That(follower.SwitchSpline(new SplineNode.Connection { Spline = main, PointIndex = 2 }, to), Is.True);
            Assert.That(follower.Spline, Is.SameAs(branch));
        }
    }
}
