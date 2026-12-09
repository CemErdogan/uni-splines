using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class TracerProjectorTests : TracerTestBase
    {
        SplineSnapper CreateProjector(SplineContainer spline, out UnityEngine.Transform target)
        {
            var projector = Create("Projector").AddComponent<SplineSnapper>();
            projector.Spline = spline;
            target = Create("Target").transform;
            projector.Target = target;
            return projector;
        }

        [Test]
        public void ProjectorDoesNotFlickerOnTheMedialAxis()
        {
            var hairpin = new[]
            {
                new ControlPoint(new float3(10f, 1f, 0f)),
                new ControlPoint(new float3(0f, 1f, 0f)),
                new ControlPoint(new float3(0f, -1f, 0f)),
                new ControlPoint(new float3(10f, -1f, 0f))
            };
            var spline = CreateSpline(hairpin, false, SplineType.Linear);
            var projector = CreateProjector(spline, out var target);
            target.position = new float3(9f, 0.01f, 0f);
            Step();
            var upper = projector.Result.Percent < 0.5;
            Assert.That(upper, Is.True);
            var flips = 0;
            var coldFlips = 0;
            var coldUpper = upper;
            for (var i = 0; i <= 400; i++)
            {
                var position = new float3(math.lerp(9f, 1f, i / 400f), (i & 1) == 0 ? 1e-6f : -1e-6f, 0f);
                target.position = position;
                Step();
                var side = projector.Result.Percent < 0.5;
                if (side != upper) flips++;
                upper = side;
                var cold = spline.Project(position).Percent < 0.5;
                if (cold != coldUpper) coldFlips++;
                coldUpper = cold;
            }
            UnityEngine.Debug.Log($"[accuracy] projector-medial-axis flips warm={flips} cold={coldFlips}");
            Assert.That(flips, Is.EqualTo(0));
        }

        [Test]
        public void ProjectorTracksAlongAndAcrossWithoutJumps([Values] EvaluateMode mode)
        {
            var spline = CreateSpline(Uneven());
            var projector = CreateProjector(spline, out var target);
            projector.Mode = mode;
            var worst = 0.0;
            var previous = -1.0;
            for (var i = 0; i <= 300; i++)
            {
                var t = i / 300.0;
                var sample = spline.Evaluate(t);
                var across = math.sin(i * 0.1f) * 0.3f;
                var position = sample.Position + sample.Up * across;
                target.position = position;
                Step();
                var percent = projector.Result.Percent;
                if (previous >= 0.0) worst = math.max(worst, math.abs(spline.GetDistance(percent) - spline.GetDistance(previous)));
                previous = percent;
                var slack = mode == EvaluateMode.Exact ? 1e-4f : 0.05f;
                Assert.That(math.distance(position, projector.Result.Position), Is.LessThanOrEqualTo(math.abs(across) + slack));
            }
            Assert.That(worst, Is.LessThan(1.0));
        }

        [Test]
        public void ProjectorMovesItsApplyTargetAndFiresTriggers()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var log = new List<string>();
            var trigger = spline.AddMarkerGroup("Main").AddTrigger(0.5, TriggerType.Forward);
            trigger.AddListener((SplineConsumer _) => log.Add("half"));
            var projector = CreateProjector(spline, out var target);
            projector.UseTriggers = true;
            var applied = Create("Applied").transform;
            projector.ApplyTarget = applied;
            projector.Motion.Offset = new float2(0f, 2f);
            target.position = new float3(3f, 5f, 0f);
            Step();
            AssertClose(new float3(3f, 2f, 0f), applied.position);
            AssertClose(new float3(3f, 5f, 0f), Position(target));
            target.position = new float3(7f, -1f, 0f);
            Step();
            Assert.That(log, Is.EqualTo(new[] { "half" }));
            target.position = new float3(2f, 0f, 0f);
            Step();
            Assert.That(log, Is.EqualTo(new[] { "half" }));
            Assert.That(projector.Result.Percent, Is.EqualTo(0.2).Within(1e-5));
        }
    }
}
