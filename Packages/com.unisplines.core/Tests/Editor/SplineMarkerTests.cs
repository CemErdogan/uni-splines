using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplineMarkerTests
    {
        int _plain;
        int _withUser;
        SplineConsumer _lastUser;

        [SetUp]
        public void SetUp()
        {
            _plain = 0;
            _withUser = 0;
            _lastUser = null;
        }

        void CountPlain()
        {
            _plain++;
        }

        void CountWithUser(SplineConsumer user)
        {
            _withUser++;
            _lastUser = user;
        }

        [Test]
        public void TypesFireOnlyInTheirDirection()
        {
            var both = new SplineMarker(0.5);
            var forward = new SplineMarker(0.5, TriggerType.Forward);
            var backward = new SplineMarker(0.5, TriggerType.Backward);
            Assert.That(both.Check(0.4, 0.6), Is.True);
            Assert.That(both.Check(0.6, 0.4), Is.True);
            Assert.That(forward.Check(0.4, 0.6), Is.True);
            Assert.That(forward.Check(0.6, 0.4), Is.False);
            Assert.That(backward.Check(0.4, 0.6), Is.False);
            Assert.That(backward.Check(0.6, 0.4), Is.True);
            Assert.That(both.Check(0.1, 0.3), Is.False);
            Assert.That(both.Check(0.7, 0.9), Is.False);
            Assert.That(both.Check(0.5, 0.5), Is.False);
        }

        [Test]
        public void IntervalExcludesTheStartAndIncludesTheEnd()
        {
            var trigger = new SplineMarker(0.5);
            Assert.That(trigger.Check(0.4, 0.5), Is.True);
            Assert.That(trigger.Check(0.5, 0.6), Is.False);
            Assert.That(trigger.Check(0.6, 0.5), Is.True);
            Assert.That(trigger.Check(0.5, 0.4), Is.False);
            var start = new SplineMarker(0.0);
            Assert.That(start.Check(0.2, 0.0), Is.True);
            Assert.That(start.Check(0.0, 0.2), Is.False);
            var end = new SplineMarker(1.0);
            Assert.That(end.Check(0.9, 1.0), Is.True);
            var steps = 0;
            var stepped = new SplineMarker(0.3);
            for (var i = 0; i < 10; i++)
            {
                if (stepped.Check(i * 0.1, (i + 1) * 0.1)) steps++;
            }
            Assert.That(steps, Is.EqualTo(1));
        }

        [Test]
        public void WorkOnceFiresOnceUntilReset()
        {
            var trigger = new SplineMarker(0.5) { WorkOnce = true };
            trigger.AddListener(CountPlain);
            Assert.That(trigger.Check(0.4, 0.6), Is.True);
            trigger.Invoke(null);
            Assert.That(_plain, Is.EqualTo(1));
            Assert.That(trigger.Check(0.6, 0.4), Is.False);
            Assert.That(trigger.Check(0.4, 0.6), Is.False);
            trigger.Reset();
            Assert.That(trigger.Check(0.4, 0.6), Is.True);
            var repeating = new SplineMarker(0.5);
            repeating.Invoke(null);
            Assert.That(repeating.Check(0.4, 0.6), Is.True);
            var disabled = new SplineMarker(0.5) { Enabled = false };
            Assert.That(disabled.Check(0.4, 0.6), Is.False);
        }

        [Test]
        public void ListenersAreAddedAndRemoved()
        {
            var trigger = new SplineMarker(0.5);
            UnityAction plain = CountPlain;
            UnityAction<SplineConsumer> withUser = CountWithUser;
            trigger.AddListener(plain);
            trigger.AddListener(withUser);
            trigger.Invoke(null);
            Assert.That(_plain, Is.EqualTo(1));
            Assert.That(_withUser, Is.EqualTo(1));
            Assert.That(_lastUser, Is.Null);
            trigger.RemoveListener(plain);
            trigger.Invoke(null);
            Assert.That(_plain, Is.EqualTo(1));
            Assert.That(_withUser, Is.EqualTo(2));
            trigger.RemoveListener(withUser);
            trigger.AddListener(plain);
            trigger.Invoke(null);
            Assert.That(_plain, Is.EqualTo(2));
            Assert.That(_withUser, Is.EqualTo(2));
            trigger.AddListener(withUser);
            trigger.RemoveAllListeners();
            trigger.Invoke(null);
            Assert.That(_plain, Is.EqualTo(2));
            Assert.That(_withUser, Is.EqualTo(2));
            var fresh = new SplineMarker(0.2);
            fresh.RemoveListener(withUser);
            fresh.RemoveAllListeners();
            fresh.Invoke(null);
            Assert.That(trigger.OnCross, Is.Not.Null);
        }

        [Test]
        public void GroupChecksEnabledTriggersAndQueriesRanges()
        {
            var gameObject = new GameObject("Spline");
            try
            {
                var spline = gameObject.AddComponent<SplineContainer>();
                var group = spline.AddMarkerGroup("Doors");
                var first = group.AddTrigger(0.2, TriggerType.Both);
                var second = group.AddTrigger(0.6, TriggerType.Forward, "Gate", Color.red);
                var third = group.AddTrigger(0.8, TriggerType.Backward);
                Assert.That(group.Name, Is.EqualTo("Doors"));
                Assert.That(group.TriggerCount, Is.EqualTo(3));
                Assert.That(second.Name, Is.EqualTo("Gate"));
                Assert.That(second.Color, Is.EqualTo(Color.red));
                Assert.That(group.GetTrigger(5), Is.Null);
                first.AddListener(CountPlain);
                second.AddListener(CountPlain);
                third.AddListener(CountPlain);
                spline.CheckTriggers(0, 0.0, 1.0);
                Assert.That(_plain, Is.EqualTo(2));
                spline.CheckTriggers(0, 1.0, 0.0);
                Assert.That(_plain, Is.EqualTo(4));
                group.Enabled = false;
                spline.CheckTriggers(0, 0.0, 1.0);
                Assert.That(_plain, Is.EqualTo(4));
                group.Enabled = true;
                second.WorkOnce = true;
                spline.CheckTriggers(0, 0.5, 0.7);
                Assert.That(_plain, Is.EqualTo(4));
                group.Reset();
                spline.CheckTriggers(0, 0.5, 0.7);
                spline.CheckTriggers(0, 0.5, 0.7);
                Assert.That(_plain, Is.EqualTo(5));
                group.Reset();
                spline.CheckTriggers(0, 0.5, 0.7);
                Assert.That(_plain, Is.EqualTo(6));
                var found = new List<SplineMarker>();
                group.GetTriggers(0.7, 0.1, found);
                Assert.That(found, Is.EqualTo(new[] { first, second }));
                group.RemoveTrigger(0);
                group.RemoveTrigger(9);
                group.GetTriggers(0.0, 1.0, found);
                Assert.That(found, Is.EqualTo(new[] { second, third }));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void RangeChecksFireInTravelOrder()
        {
            var gameObject = new GameObject("Spline");
            try
            {
                var spline = gameObject.AddComponent<SplineContainer>();
                var late = spline.AddMarkerGroup("Late");
                var early = spline.AddMarkerGroup("Early");
                var order = new List<string>();
                late.AddTrigger(0.6, TriggerType.Both).AddListener(() => order.Add("0.6"));
                late.AddTrigger(0.2, TriggerType.Both).AddListener(() => order.Add("0.2"));
                early.AddTrigger(0.4, TriggerType.Both).AddListener(() => order.Add("0.4"));
                spline.CheckTriggers(0.0, 1.0);
                Assert.That(order, Is.EqualTo(new[] { "0.2", "0.4", "0.6" }));
                order.Clear();
                spline.CheckTriggers(1.0, 0.0);
                Assert.That(order, Is.EqualTo(new[] { "0.6", "0.4", "0.2" }));
                order.Clear();
                spline.CheckTriggers(0, 0.0, 1.0);
                Assert.That(order, Is.EqualTo(new[] { "0.2", "0.6" }));
                order.Clear();
                spline.CheckTriggers(-1, 1.0, 0.0);
                Assert.That(order, Is.EqualTo(new[] { "0.6", "0.4", "0.2" }));
                order.Clear();
                spline.CheckTriggers(-2, 0.0, 1.0);
                spline.CheckTriggers(-2, 0.0, 1.0, Direction.Forward, false);
                spline.CheckTriggers(int.MinValue, 1.0, 0.0, Direction.Backward, true);
                Assert.That(order, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ContainerChecksAndResetsGroups()
        {
            var gameObject = new GameObject("Spline");
            try
            {
                var spline = gameObject.AddComponent<SplineContainer>();
                var a = spline.AddMarkerGroup("A");
                var b = spline.AddMarkerGroup("B");
                Assert.That(spline.MarkerGroupCount, Is.EqualTo(2));
                Assert.That(spline.GetMarkerGroup(1), Is.SameAs(b));
                Assert.That(spline.GetMarkerGroup(2), Is.Null);
                var once = a.AddTrigger(0.3, TriggerType.Both);
                once.WorkOnce = true;
                once.AddListener(CountPlain);
                b.AddTrigger(0.3, TriggerType.Both).AddListener(CountWithUser);
                spline.CheckTriggers(0.0, 0.5);
                Assert.That(_plain, Is.EqualTo(1));
                Assert.That(_withUser, Is.EqualTo(1));
                spline.CheckTriggers(1, 0.5, 0.0);
                spline.CheckTriggers(7, 0.0, 0.5);
                Assert.That(_plain, Is.EqualTo(1));
                Assert.That(_withUser, Is.EqualTo(2));
                spline.CheckTriggers(0, 0.5, 0.0);
                Assert.That(_plain, Is.EqualTo(1));
                spline.ResetTriggers(1);
                spline.CheckTriggers(0, 0.5, 0.0);
                Assert.That(_plain, Is.EqualTo(1));
                spline.ResetTriggers(0);
                spline.CheckTriggers(0, 0.5, 0.0);
                Assert.That(_plain, Is.EqualTo(2));
                spline.ResetTriggers();
                spline.CheckTriggers(0.0, 0.5);
                Assert.That(_plain, Is.EqualTo(3));
                spline.RemoveMarkerGroup(0);
                spline.RemoveMarkerGroup(4);
                Assert.That(spline.MarkerGroupCount, Is.EqualTo(1));
                Assert.That(spline.GetMarkerGroup(0), Is.SameAs(b));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void CheckingAndInvokingDoNotAllocate()
        {
            var gameObject = new GameObject("Spline");
            try
            {
                var spline = gameObject.AddComponent<SplineContainer>();
                var group = spline.AddMarkerGroup("A");
                for (var i = 0; i < 8; i++) group.AddTrigger(i / 8.0 + 0.05, (TriggerType)(i % 3));
                group.GetTrigger(0).AddListener(CountPlain);
                group.GetTrigger(1).AddListener(CountWithUser);
                var trigger = group.GetTrigger(2);
                var found = new List<SplineMarker>(16);
                NUnit.Framework.TestDelegate check = () =>
                {
                    spline.CheckTriggers(0.0, 1.0);
                    spline.CheckTriggers(0, 1.0, 0.0);
                    spline.ResetTriggers();
                    trigger.Check(0.1, 0.4);
                    trigger.Invoke(null);
                    group.GetTriggers(0.2, 0.7, found);
                };
                check();
                check();
                NoAllocation.Assert(check);
                Assert.That(_plain, Is.GreaterThan(0));
                Assert.That(_withUser, Is.GreaterThan(0));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }
    }
}
