using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class TracerPositionerTests : TracerTestBase
    {
        SplineAnchor CreatePositioner(SplineContainer spline, PositionMode mode, double position)
        {
            var positioner = Create("Positioner").AddComponent<SplineAnchor>();
            positioner.Spline = spline;
            positioner.Mode = mode;
            positioner.Position = position;
            return positioner;
        }

        [Test]
        public void PlacesByPercentAndByDistance([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var byPercent = CreatePositioner(spline, PositionMode.Percent, 0.3);
            var byDistance = CreatePositioner(spline, PositionMode.Distance, 7.0);
            byPercent.ForceComponentPath = !batched;
            byDistance.ForceComponentPath = !batched;
            Step();
            Assert.That(byPercent.IsBatched, Is.EqualTo(batched));
            Assert.That(byPercent.Result.Percent, Is.EqualTo(0.3).Within(1e-6));
            AssertClose(spline.Evaluate(0.3).Position, Position(byPercent));
            Assert.That(byDistance.Distance, Is.EqualTo(7.0).Within(1e-9));
            AssertClose(spline.Evaluate(spline.GetPercent(7.0)).Position, Position(byDistance));
            byDistance.Position = 9.5;
            byPercent.Mode = PositionMode.Distance;
            byPercent.Position = 2.0;
            Step();
            Assert.That(byDistance.Distance, Is.EqualTo(9.5).Within(1e-9));
            Assert.That(byPercent.Distance, Is.EqualTo(2.0).Within(1e-9));
            byDistance.SetPercent(0.5);
            Step();
            Assert.That(byDistance.Position, Is.EqualTo(byDistance.Distance).Within(1e-9));
            Assert.That(byDistance.Result.Percent, Is.EqualTo(0.5).Within(1e-6));
        }

        [Test]
        public void MovingThePositionFiresTriggers([Values] bool batched)
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var log = new List<string>();
            spline.AddMarkerGroup("Main").AddTrigger(0.5, TriggerType.Both).AddListener((SplineConsumer _) => log.Add("half"));
            var positioner = CreatePositioner(spline, PositionMode.Percent, 0.2);
            positioner.ForceComponentPath = !batched;
            positioner.UseTriggers = true;
            Step();
            positioner.Position = 0.7;
            Step(3);
            positioner.Position = 0.1;
            Step();
            Assert.That(log, Is.EqualTo(new[] { "half", "half" }));
        }

        [Test]
        public void ChainKeepsConstantSpacing([Values] bool batched, [Values] bool closed)
        {
            var spline = CreateSpline(closed ? Ring(8, 6f) : Uneven(), closed);
            var leader = CreateFollower(spline, 5f, closed ? FollowWrap.Loop : FollowWrap.PingPong);
            leader.ForceComponentPath = !batched;
            leader.StartPosition = 0.5;
            var cars = new SplineAnchor[3];
            for (var i = cars.Length - 1; i >= 0; i--)
            {
                cars[i] = Create("Car").AddComponent<SplineAnchor>();
                cars[i].Spline = spline;
                cars[i].FollowOffset = -2f;
            }
            cars[0].FollowTarget = leader;
            cars[1].FollowTarget = cars[0];
            cars[2].FollowTarget = cars[1];
            var length = (double)spline.Length;
            for (var frame = 0; frame < 400; frame++)
            {
                Step();
                double ahead = leader.Distance;
                for (var i = 0; i < cars.Length; i++)
                {
                    var expected = ahead - 2.0;
                    if (closed) expected -= math.floor(expected / length) * length;
                    else expected = math.clamp(expected, 0.0, length);
                    var distance = cars[i].Distance;
                    var error = math.abs(distance - expected);
                    if (closed) error = math.min(error, length - error);
                    Assert.That(error, Is.LessThan(1e-4), $"frame {frame} car {i}");
                    AssertClose(spline.Evaluate(spline.GetPercent(distance)).Position, Position(cars[i]), 1e-3f);
                    Assert.That(cars[i].Direction, Is.EqualTo(leader.Direction));
                    ahead = expected;
                }
            }
        }
    }
}
