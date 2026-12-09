using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class TracerSeamTriggerTests : TracerTestBase
    {
        static readonly double[] Positions = { 0.0, 1.0, 0.02, 0.98 };
        static readonly string[] Labels = { "zero", "one", "after", "before" };
        static readonly TriggerType[] Types = { TriggerType.Forward, TriggerType.Backward, TriggerType.Both };

        static List<string> AddSeamTriggers(SplineContainer spline)
        {
            var log = new List<string>();
            var group = spline.AddMarkerGroup("Seam");
            for (var t = 0; t < Types.Length; t++)
            {
                for (var p = 0; p < Positions.Length; p++)
                {
                    var name = Types[t] + "@" + Labels[p];
                    group.AddTrigger(Positions[p], Types[t]).AddListener((SplineConsumer _) => log.Add(name));
                }
            }
            return log;
        }

        [Test]
        public void ForwardTravelThroughTheSeamFiresEachTriggerOnceInOrder()
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var log = AddSeamTriggers(spline);
            spline.CheckTriggers(0.95, 0.05, Direction.Forward, true);
            Assert.That(log, Is.EqualTo(new[] { "Forward@before", "Both@before", "Forward@one", "Both@one", "Forward@zero", "Both@zero", "Forward@after", "Both@after" }));
        }

        [Test]
        public void BackwardTravelThroughTheSeamFiresEachTriggerOnceInOrder()
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var log = AddSeamTriggers(spline);
            spline.CheckTriggers(0.05, 0.95, Direction.Backward, true);
            Assert.That(log, Is.EqualTo(new[] { "Backward@after", "Both@after", "Backward@zero", "Both@zero", "Backward@one", "Both@one", "Backward@before", "Both@before" }));
        }

        [Test]
        public void StoppingOnTheSeamFiresItsTriggersOnArrivalAndTheOtherSideOnDeparture([Values] bool forward)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var log = AddSeamTriggers(spline);
            if (forward)
            {
                spline.CheckTriggers(0.9, 1.0, Direction.Forward, false);
                Assert.That(log, Is.EqualTo(new[] { "Forward@before", "Both@before", "Forward@one", "Both@one" }));
                log.Clear();
                spline.CheckTriggers(1.0, 0.05, Direction.Forward, true);
                Assert.That(log, Is.EqualTo(new[] { "Forward@zero", "Both@zero", "Forward@after", "Both@after" }));
            }
            else
            {
                spline.CheckTriggers(0.1, 0.0, Direction.Backward, false);
                Assert.That(log, Is.EqualTo(new[] { "Backward@after", "Both@after", "Backward@zero", "Both@zero" }));
                log.Clear();
                spline.CheckTriggers(0.0, 0.95, Direction.Backward, true);
                Assert.That(log, Is.EqualTo(new[] { "Backward@one", "Both@one", "Backward@before", "Both@before" }));
            }
        }

        [Test]
        public void ArrivingExactlyOnTheSeamFiresBothSeamTriggers([Values] bool forward)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var log = AddSeamTriggers(spline);
            if (forward)
            {
                spline.CheckTriggers(0.9, 0.0, Direction.Forward, true);
                Assert.That(log, Is.EqualTo(new[] { "Forward@before", "Both@before", "Forward@one", "Both@one", "Forward@zero", "Both@zero" }));
            }
            else
            {
                spline.CheckTriggers(0.1, 1.0, Direction.Backward, true);
                Assert.That(log, Is.EqualTo(new[] { "Backward@after", "Both@after", "Backward@zero", "Both@zero", "Backward@one", "Both@one" }));
            }
        }

        [Test]
        public void FullLapFiresEveryMatchingTriggerOnce([Values] bool forward)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var log = AddSeamTriggers(spline);
            var direction = forward ? Direction.Forward : Direction.Backward;
            spline.CheckTriggers(0.5, 0.5, direction, true);
            Assert.That(log.Count, Is.EqualTo(8));
            spline.GetMarkerGroup(0).GetTrigger(0).WorkOnce = true;
            log.Clear();
            spline.CheckTriggers(0, 0.5, 0.5, direction, true);
            Assert.That(log.Count, Is.EqualTo(forward ? 7 : 8));
            log.Clear();
            spline.CheckTriggers(7, 0.5, 0.5, direction, true);
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void WrapAwareCheckDoesNotAllocate()
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var crossings = new int[1];
            var group = spline.AddMarkerGroup("Seam");
            for (var i = 0; i < 6; i++) group.AddTrigger(i / 6.0, TriggerType.Both).AddListener((SplineConsumer _) => crossings[0]++);
            NUnit.Framework.TestDelegate check = () =>
            {
                spline.CheckTriggers(0.9, 0.2, Direction.Forward, true);
                spline.CheckTriggers(0, 0.2, 0.9, Direction.Backward, true);
            };
            ControllerTestScene.AssertNoAllocation(check);
            Assert.That(crossings[0], Is.GreaterThan(0));
        }

        [Test]
        public void ExistingCheckTreatsASeamCrossingAsTheLongWayRound()
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            var log = AddSeamTriggers(spline);
            spline.CheckTriggers(0.95, 0.05);
            spline.CheckTriggers(0.05, 0.95);
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void TracersCrossingTheSeamFireTheSameTriggersAsTheContainer([Values] bool batched, [Values] bool backward, [Values] bool clipped)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            spline.SampleMode = SampleMode.Uniform;
            var log = AddSeamTriggers(spline);
            var follower = CreateFollower(spline, 0f, FollowWrap.Loop);
            follower.ForceComponentPath = !batched;
            follower.UseTriggers = true;
            if (clipped) follower.SetClipRange(0.6, 0.4);
            follower.Direction = backward ? Direction.Backward : Direction.Forward;
            follower.StartPosition = clipped ? (backward ? 0.6 : 0.3) : (backward ? 0.1 : 0.9);
            Step();
            log.Clear();
            var start = follower.Result;
            var global = follower.UnclipPercent(start.Percent);
            follower.Speed = (float)(0.2 * spline.Length / Frame);
            Step();
            var end = follower.UnclipPercent(follower.Result.Percent);
            var expected = new List<string>();
            var probe = new List<string>(log);
            log.Clear();
            spline.CheckTriggers(global, end, follower.Direction, true);
            expected.AddRange(log);
            Assert.That(probe, Is.EqualTo(expected), $"from {global} to {end}");
            Assert.That(probe.Count, Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void ProjectorCrossingTheSeamFiresEachTriggerOnce([Values] bool backward)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            spline.SampleMode = SampleMode.Uniform;
            var log = AddSeamTriggers(spline);
            var projector = Create("Projector").AddComponent<SplineSnapper>();
            projector.Spline = spline;
            projector.UseTriggers = true;
            var target = Create("Target").transform;
            projector.Target = target;
            target.position = spline.EvaluatePosition(backward ? 0.05 : 0.95);
            Step(2);
            log.Clear();
            target.position = spline.EvaluatePosition(backward ? 0.95 : 0.05);
            Step();
            Assert.That(log.Count, Is.EqualTo(8));
            for (var i = 0; i < log.Count; i++) Assert.That(log[i].StartsWith(backward ? "Forward" : "Backward"), Is.False, log[i]);
        }

        [Test]
        public void ProjectorOnAWrappingClipCrossesTheSeamBetweenItsTwoParts([Values] bool backward)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            spline.SampleMode = SampleMode.Uniform;
            var log = AddSeamTriggers(spline);
            var middle = spline.AddMarkerGroup("Middle");
            middle.AddTrigger(0.5, TriggerType.Both).AddListener((SplineConsumer _) => log.Add("middle"));
            var projector = Create("Projector").AddComponent<SplineSnapper>();
            projector.Spline = spline;
            projector.SetClipRange(0.6, 0.4);
            projector.UseTriggers = true;
            projector.MarkerGroup = -1;
            var target = Create("Target").transform;
            projector.Target = target;
            target.position = spline.EvaluatePosition(backward ? 0.35 : 0.65);
            Step(2);
            log.Clear();
            target.position = spline.EvaluatePosition(backward ? 0.65 : 0.35);
            Step();
            Assert.That(log.Count, Is.EqualTo(8));
            for (var i = 0; i < log.Count; i++) Assert.That(log[i].StartsWith(backward ? "Forward" : "Backward") || log[i] == "middle", Is.False, log[i]);
        }

        [Test]
        public void ClippedProjectorJumpsAcrossTheClipWithoutCrossingTheSeam([Values] bool backward)
        {
            var spline = CreateSpline(Ring(8, 5f), true);
            spline.SampleMode = SampleMode.Uniform;
            var log = AddSeamTriggers(spline);
            var middle = spline.AddMarkerGroup("Middle");
            middle.AddTrigger(0.5, TriggerType.Both).AddListener((SplineConsumer _) => log.Add("middle"));
            var projector = Create("Projector").AddComponent<SplineSnapper>();
            projector.Spline = spline;
            projector.SetClipRange(0.1, 0.9);
            projector.UseTriggers = true;
            projector.MarkerGroup = -1;
            var target = Create("Target").transform;
            projector.Target = target;
            target.position = spline.EvaluatePosition(backward ? 0.85 : 0.15);
            Step(2);
            log.Clear();
            target.position = spline.EvaluatePosition(backward ? 0.15 : 0.85);
            Step();
            Assert.That(log, Is.EqualTo(new[] { "middle" }));
        }
    }
}
