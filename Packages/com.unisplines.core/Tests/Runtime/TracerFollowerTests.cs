using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class TracerFollowerTests : TracerTestBase
    {
        [Test]
        public void UniformSpeedIsExactOnUnevenPointSpacing([Values] bool batched, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            var spline = CreateSpline(Uneven());
            spline.SampleMode = mode;
            var follower = CreateFollower(spline, 7f);
            follower.ForceComponentPath = !batched;
            Step();
            Assert.That(follower.IsBatched, Is.EqualTo(batched));
            var step = 7.0 * Frame;
            var previous = follower.Result.Percent;
            var worst = 0.0;
            for (var i = 0; i < 200; i++)
            {
                Step();
                var percent = follower.Result.Percent;
                if (percent >= 1.0) break;
                var travelled = spline.CalculateLength(previous, percent);
                worst = math.max(worst, math.abs(travelled - step));
                AssertClose(follower.Result.Position, Position(follower));
                previous = percent;
            }
            Assert.That(worst, Is.LessThan(3e-4), $"worst per-frame error {worst}");
            Assert.That(previous, Is.GreaterThan(0.5));
        }

        [Test]
        public void DistanceIsSpeedTimesTime([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 3f);
            follower.ForceComponentPath = !batched;
            Step(50);
            Assert.That(follower.Distance, Is.EqualTo(50 * 3.0 * Frame).Within(1e-9));
            follower.Speed = 5f;
            Step(10);
            Assert.That(follower.Distance, Is.EqualTo(50 * 3.0 * Frame + 10 * 5.0 * Frame).Within(1e-9));
            follower.Speed = -4f;
            Assert.That(follower.Speed, Is.EqualTo(0f));
            var before = follower.Distance;
            Step(5);
            Assert.That(follower.Distance, Is.EqualTo(before));
        }

        [Test]
        public void KeepsRelativePositionWhenTheSplineChangesLength([Values] bool batched)
        {
            var spline = CreateSpline(Line(11, 1f));
            var follower = CreateFollower(spline, 0f);
            follower.ForceComponentPath = !batched;
            Step();
            follower.SetDistance(6f);
            Step();
            Assert.That(follower.IsBatched, Is.EqualTo(batched));
            spline.SetPoints(Line(11, 0.5f));
            Step();
            Assert.That(follower.Distance, Is.EqualTo(3.0).Within(1e-4));
            AssertClose(new float3(3f, 0f, 0f), Position(follower));
            spline.SetPoints(Line(21, 1f));
            Step();
            Assert.That(follower.Distance, Is.EqualTo(12.0).Within(1e-4));
            AssertClose(new float3(12f, 0f, 0f), Position(follower));
        }

        [Test]
        public void TimeModeFinishesInDuration([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 0f);
            follower.ForceComponentPath = !batched;
            follower.FollowMode = FollowMode.Time;
            follower.Duration = 1.5f;
            var ends = 0;
            var endStep = -1;
            var step = 0;
            follower.OnEndReached += _ =>
            {
                ends++;
                endStep = step;
            };
            for (step = 1; step <= 120; step++) Step();
            Assert.That(ends, Is.EqualTo(1));
            Assert.That(endStep, Is.InRange(90, 91));
            Assert.That(follower.Result.Percent, Is.EqualTo(1.0));
        }

        [Test]
        public void DefaultWrapStopsAndFiresEndOnce([Values] bool batched)
        {
            var spline = CreateSpline(Line(3, 1f));
            var follower = CreateFollower(spline, 30f);
            follower.ForceComponentPath = !batched;
            var ends = 0;
            follower.OnEndReached += _ => ends++;
            Step(20);
            Assert.That(ends, Is.EqualTo(1));
            Assert.That(follower.Result.Percent, Is.EqualTo(1.0));
            AssertClose(new float3(2f, 0f, 0f), Position(follower));
        }

        [Test]
        public void LoopWrapsAndCountsEnds([Values] bool batched, [Values] bool closed)
        {
            var spline = CreateSpline(closed ? Ring(6, 4f) : Uneven(), closed);
            var follower = CreateFollower(spline, 40f, FollowWrap.Loop);
            follower.ForceComponentPath = !batched;
            var ends = 0;
            follower.OnEndReached += _ => ends++;
            var length = (double)spline.Length;
            const int steps = 150;
            Step(steps);
            var travelled = steps * 40.0 * Frame;
            var expected = travelled - math.floor(travelled / length) * length;
            Assert.That(follower.Distance, Is.EqualTo(expected).Within(1e-4));
            Assert.That(ends, Is.EqualTo((int)math.floor(travelled / length)));
        }

        [Test]
        public void PingPongReflectsAndAlternatesEvents([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 60f, FollowWrap.PingPong);
            follower.ForceComponentPath = !batched;
            var log = new System.Collections.Generic.List<int>();
            follower.OnEndReached += _ => log.Add(1);
            follower.OnBeginningReached += _ => log.Add(-1);
            var length = (double)spline.Length;
            const int steps = 200;
            Step(steps);
            var travelled = steps * 60.0 * Frame;
            var phase = travelled - math.floor(travelled / (2.0 * length)) * 2.0 * length;
            var expected = phase <= length ? phase : 2.0 * length - phase;
            Assert.That(follower.Distance, Is.EqualTo(expected).Within(1e-4));
            Assert.That(follower.Direction, Is.EqualTo(phase <= length ? Direction.Forward : Direction.Backward));
            Assert.That(log.Count, Is.EqualTo((int)math.floor(travelled / length)));
            for (var i = 0; i < log.Count; i++) Assert.That(log[i], Is.EqualTo(i % 2 == 0 ? 1 : -1));
        }

        [Test]
        public void MoveStepsManually([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 10f);
            follower.ForceComponentPath = !batched;
            follower.Follow = false;
            Step(3);
            Assert.That(follower.Distance, Is.EqualTo(0.0));
            follower.Move(3f);
            Assert.That(follower.Distance, Is.EqualTo(3.0).Within(1e-9));
            follower.Move(-1f);
            Assert.That(follower.Distance, Is.EqualTo(2.0).Within(1e-9));
            Step(3);
            Assert.That(follower.Distance, Is.EqualTo(2.0).Within(1e-9));
            AssertClose(spline.Evaluate(spline.GetPercent(2.0)).Position, Position(follower));
        }

        [Test]
        public void MoveBeforeTheFirstTickStartsAtTheStartPosition([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 10f);
            follower.ForceComponentPath = !batched;
            follower.Follow = false;
            follower.StartPosition = 0.4;
            follower.Move(1f);
            var expected = spline.GetDistance(0.4) + 1.0;
            Assert.That(follower.Distance, Is.EqualTo(expected).Within(1e-6));
            Step(3);
            Assert.That(follower.Distance, Is.EqualTo(expected).Within(1e-6));
        }

        [Test]
        public void ChangingTheStartMarksTheMoverDirty()
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 0f);
            Step();
            follower.StartPosition = 0.6;
            Assert.That(follower.IsDirty, Is.True);
            Step();
            follower.StartPosition = 0.6;
            Assert.That(follower.IsDirty, Is.False);
            follower.StartFromProjection = true;
            Assert.That(follower.IsDirty, Is.True);
            Step();
            follower.StartFromProjection = true;
            Assert.That(follower.IsDirty, Is.False);
        }

        [Test]
        public void BackwardDirectionReachesTheBeginningOnce([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 20f);
            follower.ForceComponentPath = !batched;
            follower.StartPosition = 1.0;
            follower.Direction = Direction.Backward;
            var beginnings = 0;
            var ends = 0;
            follower.OnBeginningReached += _ => beginnings++;
            follower.OnEndReached += _ => ends++;
            var length = spline.Length;
            Step(1);
            Assert.That(follower.Distance, Is.EqualTo(length - 20.0 * Frame).Within(1e-4));
            Step(200);
            Assert.That(beginnings, Is.EqualTo(1));
            Assert.That(ends, Is.EqualTo(0));
            Assert.That(follower.Result.Percent, Is.EqualTo(0.0));
        }

        [Test]
        public void StartsAtPercentDistanceOrProjection()
        {
            var spline = CreateSpline(Uneven());
            var byPercent = CreateFollower(spline, 0f);
            byPercent.StartPosition = 0.4;
            var byDistance = CreateFollower(spline, 0f);
            var byProjection = CreateFollower(spline, 0f);
            byProjection.StartFromProjection = true;
            var expected = spline.Evaluate(0.7).Position;
            byProjection.transform.position = expected + new float3(0f, 0f, 0.05f);
            byDistance.SetDistance(6f);
            Step();
            Assert.That(byPercent.Result.Percent, Is.EqualTo(0.4).Within(1e-6));
            Assert.That(byDistance.Distance, Is.EqualTo(6.0).Within(1e-9));
            AssertClose(spline.Evaluate(spline.GetPercent(6.0)).Position, Position(byDistance));
            var projected = spline.Project(expected + new float3(0f, 0f, 0.05f));
            Assert.That(byProjection.Result.Percent, Is.EqualTo(projected.Percent).Within(1e-6));
            AssertClose(expected, Position(byProjection), 0.06f);
        }

        [Test]
        public void ClipRangeLimitsTravel([Values] bool batched)
        {
            var spline = CreateSpline(Uneven());
            var follower = CreateFollower(spline, 25f);
            follower.ForceComponentPath = !batched;
            follower.SetClipRange(0.2, 0.6);
            Step(1);
            Assert.That(follower.Result.Percent, Is.GreaterThan(0.0));
            var clipLength = spline.CalculateLength(0.2, 0.6);
            Step(400);
            Assert.That(follower.Result.Percent, Is.EqualTo(1.0));
            Assert.That(follower.Distance, Is.EqualTo(clipLength).Within(1e-3));
            AssertClose(spline.Evaluate(0.6).Position, Position(follower), 1e-3f);
        }

        [Test]
        public void SpeedModifierScalesSpeedInsideItsRegion([Values] bool batched)
        {
            var spline = CreateSpline(Line(11, 1f));
            var follower = CreateFollower(spline, 6f);
            follower.ForceComponentPath = !batched;
            follower.SpeedModifier.Keys = new[] { new SpeedKey(new ModifierRegion(0.0, 1.0), 2f, SpeedModifierMode.Multiply) };
            Step(10);
            Assert.That(follower.Distance, Is.EqualTo(10 * 12.0 * Frame).Within(1e-6));
            follower.SpeedModifier.Keys = new[] { new SpeedKey(new ModifierRegion(0.0, 1.0), 1.5f) };
            var before = follower.Distance;
            Step(10);
            Assert.That(follower.Distance - before, Is.EqualTo(10 * 7.5 * Frame).Within(1e-6));
        }

        [Test]
        public void SpeedKeysApplyInOrderAndScaleWithTheBlend([Values] bool batched)
        {
            var spline = CreateSpline(Line(41, 1f));
            var follower = CreateFollower(spline, 6f);
            follower.ForceComponentPath = !batched;
            var region = new ModifierRegion(0.0, 1.0);
            follower.SpeedModifier.Keys = new[] { new SpeedKey(region, 5f), new SpeedKey(region, 2f, SpeedModifierMode.Multiply) };
            Step(10);
            Assert.That(follower.Distance, Is.EqualTo(10 * 22.0 * Frame).Within(1e-6));
            follower.SpeedModifier.Blend = 0.5f;
            var before = follower.Distance;
            Step(10);
            Assert.That(follower.Distance - before, Is.EqualTo(10 * 12.75 * Frame).Within(1e-6));
        }
    }
}
