using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class TracerEventTests : TracerTestBase
    {
        SplineNode Connect(SplineContainer a, int pointA, SplineContainer b, int pointB)
        {
            var node = Create("Node").AddComponent<SplineNode>();
            node.Type = NodeType.Free;
            node.transform.position = a.GetPointPosition(pointA);
            node.AddConnection(a, pointA);
            node.AddConnection(b, pointB);
            return node;
        }

        static void AddTrigger(MarkerGroup group, double position, TriggerType type, string name, List<string> log, bool workOnce = false)
        {
            var trigger = group.AddTrigger(position, type);
            trigger.Name = name;
            trigger.WorkOnce = workOnce;
            trigger.AddListener((SplineConsumer _) => log.Add(name));
        }

        [Test]
        public void TriggersFireInOrderOnceAcrossTheSeam([Values] bool batched)
        {
            var spline = CreateSpline(Ring(8, 6f), true);
            spline.SampleMode = SampleMode.Uniform;
            var log = new List<string>();
            var group = spline.AddMarkerGroup("Main");
            AddTrigger(group, 0.5, TriggerType.Both, "half", log);
            AddTrigger(group, 0.05, TriggerType.Both, "a", log);
            AddTrigger(group, 0.9, TriggerType.Both, "c", log);
            AddTrigger(group, 0.0, TriggerType.Both, "zero", log);
            AddTrigger(group, 0.95, TriggerType.Backward, "back", log);
            AddTrigger(group, 0.02, TriggerType.Forward, "once", log, true);
            var follower = CreateFollower(spline, 0f, FollowWrap.Loop);
            follower.ForceComponentPath = !batched;
            follower.UseTriggers = true;
            follower.StartPosition = 0.85;
            Step();
            Assert.That(log, Is.Empty);
            var length = spline.Length;
            follower.Speed = 0.25f * length / Frame;
            Step();
            Assert.That(log, Is.EqualTo(new[] { "c", "zero", "once", "a" }));
            log.Clear();
            follower.Speed = 0f;
            follower.SetPercent(0.85);
            Step();
            follower.Speed = 0.25f * length / Frame;
            Step();
            Assert.That(log, Is.EqualTo(new[] { "c", "zero", "a" }));
            log.Clear();
            follower.Direction = Direction.Backward;
            Step();
            Assert.That(log, Is.EqualTo(new[] { "a", "zero", "back", "c" }));
            log.Clear();
            follower.Speed = 0f;
            Step(3);
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void MarkerGroupSelectionAndSetPercent()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var log = new List<string>();
            AddTrigger(spline.AddMarkerGroup("First"), 0.3, TriggerType.Both, "first", log);
            AddTrigger(spline.AddMarkerGroup("Second"), 0.4, TriggerType.Both, "second", log);
            var follower = CreateFollower(spline, 0f);
            follower.UseTriggers = true;
            follower.MarkerGroup = 1;
            Step();
            follower.SetPercent(0.5);
            Assert.That(log, Is.Empty);
            follower.SetPercent(0.0, true);
            Assert.That(log, Is.EqualTo(new[] { "second" }));
            follower.MarkerGroup = -1;
            follower.SetPercent(0.5, true);
            Assert.That(log, Is.EqualTo(new[] { "second", "first", "second" }));
        }

        [Test]
        public void OnNodeReportsEveryNodePassedInOneStep([Values] bool batched)
        {
            var spline = CreateSpline(Line(8, 2f), false, SplineType.Linear);
            for (var i = 2; i <= 6; i += 2)
            {
                var stub = CreateSpline(new[] { new ControlPoint(new float3(i * 2f, 0f, 0f)), new ControlPoint(new float3(i * 2f, 0f, 3f)) }, false, SplineType.Linear);
                Connect(spline, i, stub, 0);
            }
            var follower = CreateFollower(spline, 13f / Frame);
            follower.ForceComponentPath = !batched;
            var passed = new List<int>();
            var calls = 0;
            follower.OnNode += (tracer, junctions) =>
            {
                calls++;
                for (var i = 0; i < junctions.Count; i++) passed.Add(junctions[i].PointIndex);
            };
            Step();
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(passed, Is.EqualTo(new[] { 2, 4, 6 }));
            passed.Clear();
            follower.Direction = Direction.Backward;
            Step();
            Assert.That(passed, Is.EqualTo(new[] { 6, 4, 2 }));
            passed.Clear();
            Step();
            Assert.That(passed, Is.Empty);
            follower.Speed = 0f;
            follower.SetPercent(1.0, false, true);
            Assert.That(passed, Is.EqualTo(new[] { 2, 4, 6 }));
        }

        [Test]
        public void SwitchSplineKeepsTravelContinuous([Values] bool batched, [Values] bool opposite)
        {
            var main = CreateSpline(Line(5, 5f), false, SplineType.Linear);
            var branchPoints = opposite
                ? new[] { new ControlPoint(new float3(20f, 0f, 5f)), new ControlPoint(new float3(10f, 0f, 0f)), new ControlPoint(new float3(0f, 0f, -5f)) }
                : new[] { new ControlPoint(new float3(10f, 0f, -10f)), new ControlPoint(new float3(10f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 10f)) };
            var branch = CreateSpline(branchPoints, false, SplineType.Linear);
            Connect(main, 2, branch, 1);
            var follower = CreateFollower(main, 6f);
            follower.ForceComponentPath = !batched;
            var switches = 0;
            follower.OnNode += (tracer, junctions) =>
            {
                for (var i = 0; i < junctions.Count; i++)
                {
                    var junction = junctions[i];
                    if (!ReferenceEquals(junction.Connection.Spline, branch)) continue;
                    switches++;
                    tracer.SwitchSpline(new SplineNode.Connection { Spline = tracer.Spline, PointIndex = junction.PointIndex }, junction.Connection);
                    return;
                }
            };
            const int steps = 150;
            Step(steps);
            var travelled = (float)(steps * 6.0 * Frame);
            Assert.That(switches, Is.EqualTo(1));
            Assert.That(follower.Spline, Is.SameAs(branch));
            var past = travelled - 10f;
            if (opposite)
            {
                Assert.That(follower.Direction, Is.EqualTo(Direction.Backward));
                AssertClose(new float3(10f, 0f, 0f) + math.normalize(new float3(10f, 0f, 5f)) * past, Position(follower), 1e-3f);
            }
            else
            {
                Assert.That(follower.Direction, Is.EqualTo(Direction.Forward));
                AssertClose(new float3(10f, 0f, past), Position(follower), 1e-3f);
            }
        }
    }
}
