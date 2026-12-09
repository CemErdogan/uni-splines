using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class SplineConsumerPlayModeTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        static ControlPoint[] Wave(int count, float spacing = 2f, float phase = 0f)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i * spacing, math.sin(i * 0.7f + phase) * 2f, math.cos(i * 0.3f + phase)));
            return points;
        }

        static ControlPoint[] Ring(int count, float radius)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                points[i] = new ControlPoint(new float3(math.cos(angle) * radius, 0f, math.sin(angle) * radius));
            }
            return points;
        }

        SplineContainer CreateSpline(string name, ControlPoint[] points, bool closed = false)
        {
            var spline = Create(name).AddComponent<SplineContainer>();
            spline.Closed = closed;
            spline.SetPoints(points, SplineSpace.Local);
            return spline;
        }

        SplineConsumerProbe CreateUser(SplineContainer spline, UpdateMethod method = UpdateMethod.Update)
        {
            var user = Create("User").AddComponent<SplineConsumerProbe>();
            user.UpdateMethod = method;
            user.Spline = spline;
            return user;
        }

        PhaseProbe CreateProbe()
        {
            return Create("Probe").AddComponent<PhaseProbe>();
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-3f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void SubscribersAreTrackedOnce()
        {
            var spline = CreateSpline("Spline", Wave(5));
            Assert.That(spline.SubscriberCount, Is.EqualTo(0));
            var user = Create("User").AddComponent<SplineConsumerProbe>();
            spline.Register(user);
            spline.Register(user);
            Assert.That(spline.SubscriberCount, Is.EqualTo(1));
            Assert.That(spline.GetSubscriber(0), Is.SameAs(user));
            Assert.That(spline.GetSubscriber(5), Is.Null);
            Assert.That(spline.IsSubscribed(user), Is.True);
            spline.Unregister(user);
            Assert.That(spline.SubscriberCount, Is.EqualTo(0));
            Assert.That(spline.IsSubscribed(user), Is.False);
            var users = new SplineConsumerProbe[4];
            for (var i = 0; i < users.Length; i++) users[i] = CreateUser(spline);
            Assert.That(spline.SubscriberCount, Is.EqualTo(4));
            users[1].enabled = false;
            Assert.That(spline.SubscriberCount, Is.EqualTo(3));
            Assert.That(spline.IsSubscribed(users[1]), Is.False);
            for (var i = 0; i < users.Length; i++)
            {
                if (i != 1) Assert.That(spline.IsSubscribed(users[i]), Is.True);
            }
            users[1].enabled = true;
            Object.DestroyImmediate(users[3].gameObject);
            Assert.That(spline.SubscriberCount, Is.EqualTo(3));
            Assert.That(spline.IsSubscribed(users[1]), Is.True);
        }

        [UnityTest]
        public IEnumerator BuildRunsOncePerFrameHoweverOftenRebuildIsCalled()
        {
            var spline = CreateSpline("Spline", Wave(8));
            var user = CreateUser(spline);
            yield return null;
            yield return null;
            var probe = CreateProbe();
            var frames = 0;
            var buildsBefore = user.Builds;
            var lateBuilds = new List<int>();
            probe.OnUpdate = () =>
            {
                frames++;
                for (var i = 0; i < 7; i++) user.Rebuild();
            };
            probe.OnLateUpdate = () => lateBuilds.Add(user.Builds);
            for (var i = 0; i < 4; i++) yield return null;
            probe.OnUpdate = null;
            yield return null;
            Assert.That(frames, Is.GreaterThanOrEqualTo(3));
            for (var i = 1; i < lateBuilds.Count; i++) Assert.That(lateBuilds[i] - lateBuilds[i - 1], Is.EqualTo(1));
            Assert.That(user.Builds - buildsBefore, Is.EqualTo(frames));
            Assert.That(user.PostBuilds, Is.EqualTo(user.Builds));
            var idle = user.Builds;
            for (var i = 0; i < 4; i++) yield return null;
            Assert.That(user.Builds, Is.EqualTo(idle));
        }

        [UnityTest]
        public IEnumerator AutoRebuildFollowsTheSplineVersion()
        {
            var spline = CreateSpline("Spline", Wave(8));
            var user = CreateUser(spline);
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(1));
            Assert.That(user.SampleCount, Is.GreaterThan(2));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(user.Builds, Is.EqualTo(1));
            var probe = CreateProbe();
            var frame = 0;
            probe.OnUpdate = () =>
            {
                frame++;
                spline.SetPointPosition(3, new float3(frame, 5f, 0f));
                spline.SetPointPosition(4, new float3(frame, 6f, 0f));
            };
            for (var i = 0; i < 3; i++) yield return null;
            probe.OnUpdate = null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(1 + frame));
            user.GetSample(user.SampleCount - 1, out var last);
            AssertClose(spline.EvaluatePosition(1.0), last.Position);
            user.AutoRebuild = false;
            yield return null;
            yield return null;
            var builds = user.Builds;
            spline.SetPointPosition(2, new float3(0f, 40f, 0f));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds));
            user.RebuildImmediate();
            Assert.That(user.Builds, Is.EqualTo(builds + 1));
            spline.SetPointPosition(2, new float3(0f, 30f, 0f));
            user.Rebuild();
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 2));
        }

        IEnumerator AssertRunPhase(UpdateMethod method)
        {
            var spline = CreateSpline("Spline", Wave(6));
            var runner = CreateUser(spline, method);
            runner.RunEveryTick = true;
            var idle = CreateUser(spline, method);
            var probe = CreateProbe();
            var marker = UpdateMode.None;
            var wrongPhase = 0;
            probe.OnUpdate = () => marker = UpdateMode.Update;
            probe.OnLateUpdate = () => marker = UpdateMode.LateUpdate;
            runner.OnRun = () =>
            {
                var phase = Time.inFixedTimeStep ? UpdateMode.FixedUpdate : marker;
                if (phase != UpdateMode.None && phase != (UpdateMode)method) wrongPhase++;
            };
            for (var i = 0; i < 200 && runner.Runs < 3; i++) yield return method == UpdateMethod.FixedUpdate ? new WaitForFixedUpdate() : null;
            Assert.That(runner.Runs, Is.GreaterThanOrEqualTo(3));
            Assert.That(wrongPhase, Is.EqualTo(0));
            Assert.That(idle.Runs, Is.EqualTo(0));
            Assert.That(idle.Builds, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RunIsCalledInTheUpdatePhase()
        {
            return AssertRunPhase(UpdateMethod.Update);
        }

        [UnityTest]
        public IEnumerator RunIsCalledInTheLateUpdatePhase()
        {
            return AssertRunPhase(UpdateMethod.LateUpdate);
        }

        [UnityTest]
        public IEnumerator RunIsCalledInTheFixedUpdatePhase()
        {
            return AssertRunPhase(UpdateMethod.FixedUpdate);
        }

        [UnityTest]
        public IEnumerator ChangingUpdateMethodMovesTheRunPhase()
        {
            var spline = CreateSpline("Spline", Wave(6));
            var user = CreateUser(spline);
            user.RunEveryTick = true;
            var probe = CreateProbe();
            var marker = UpdateMode.None;
            var late = 0;
            probe.OnUpdate = () => marker = UpdateMode.Update;
            probe.OnLateUpdate = () => marker = UpdateMode.LateUpdate;
            user.OnRun = () =>
            {
                if (!Time.inFixedTimeStep && marker == UpdateMode.LateUpdate) late++;
            };
            yield return null;
            Assert.That(late, Is.EqualTo(0));
            user.UpdateMethod = UpdateMethod.LateUpdate;
            var runs = user.Runs;
            yield return null;
            yield return null;
            Assert.That(late, Is.EqualTo(user.Runs - runs));
            Assert.That(late, Is.GreaterThanOrEqualTo(2));
        }

        [UnityTest]
        public IEnumerator ReassigningTheSplineResubscribesAndRebuilds()
        {
            var first = CreateSpline("First", Wave(6));
            var second = CreateSpline("Second", Wave(9, 3f, 1f));
            var user = CreateUser(first);
            yield return null;
            yield return null;
            Assert.That(first.IsSubscribed(user), Is.True);
            var builds = user.Builds;
            user.Spline = second;
            Assert.That(first.IsSubscribed(user), Is.False);
            Assert.That(second.IsSubscribed(user), Is.True);
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 1));
            user.GetSample(user.SampleCount - 1, out var last);
            AssertClose(second.EvaluatePosition(1.0), last.Position);
            AssertClose(second.EvaluatePosition(0.4), user.EvaluatePosition(0.4));
            first.SetPointPosition(1, new float3(0f, 50f, 0f));
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 1));
            user.Spline = null;
            Assert.That(second.SubscriberCount, Is.EqualTo(0));
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 2));
            Assert.That(user.SampleCount, Is.EqualTo(0));
            Assert.That(user.Evaluate(0.5).Position, Is.EqualTo(float3.zero));
        }

        [UnityTest]
        public IEnumerator BuildOnAwakeAndBuildOnEnableBuildImmediately()
        {
            var spline = CreateSpline("Spline", Wave(6));
            var awakeObject = Create("Awake");
            awakeObject.SetActive(false);
            var awake = awakeObject.AddComponent<SplineConsumerProbe>();
            awake.Spline = spline;
            awake.BuildOnAwake = true;
            var plainObject = Create("Plain");
            plainObject.SetActive(false);
            var plain = plainObject.AddComponent<SplineConsumerProbe>();
            plain.Spline = spline;
            var enableObject = Create("Enable");
            enableObject.SetActive(false);
            var onEnable = enableObject.AddComponent<SplineConsumerProbe>();
            onEnable.Spline = spline;
            onEnable.BuildOnEnable = true;
            awakeObject.SetActive(true);
            plainObject.SetActive(true);
            enableObject.SetActive(true);
            Assert.That(awake.Builds, Is.EqualTo(1));
            Assert.That(awake.SampleCount, Is.GreaterThan(2));
            Assert.That(onEnable.Builds, Is.EqualTo(1));
            Assert.That(plain.Builds, Is.EqualTo(0));
            awake.enabled = false;
            awake.enabled = true;
            onEnable.enabled = false;
            onEnable.enabled = true;
            Assert.That(awake.Builds, Is.EqualTo(1));
            Assert.That(onEnable.Builds, Is.EqualTo(2));
            yield return null;
            yield return null;
            Assert.That(plain.Builds, Is.EqualTo(1));
            Assert.That(awake.Builds, Is.EqualTo(1));
            Assert.That(onEnable.Builds, Is.EqualTo(2));
            plain.AutoRebuild = false;
            yield return null;
            yield return null;
            var builds = plain.Builds;
            plain.enabled = false;
            spline.SetPointPosition(2, new float3(1f, 9f, 0f));
            plain.enabled = true;
            yield return null;
            yield return null;
            Assert.That(plain.Builds, Is.EqualTo(builds));
        }

        static void AssertMonotonicClipSamples(SplineConsumerProbe user)
        {
            var samples = user.BuiltSamples;
            Assert.That(samples.Length, Is.GreaterThan(2));
            Assert.That(samples[0].Percent, Is.EqualTo(0.0));
            Assert.That(samples[samples.Length - 1].Percent, Is.EqualTo(1.0));
            for (var i = 1; i < samples.Length; i++) Assert.That(samples[i].Percent, Is.GreaterThan(samples[i - 1].Percent), $"sample {i}");
        }

        [UnityTest]
        public IEnumerator ClipRangeSamplesStartAndEndAtTheClipEnds()
        {
            var spline = CreateSpline("Spline", Wave(10));
            var user = CreateUser(spline);
            user.SetClipRange(0.23, 0.71);
            yield return null;
            yield return null;
            AssertMonotonicClipSamples(user);
            var samples = user.BuiltSamples;
            AssertClose(spline.Evaluate(0.23, EvaluateMode.Cached).Position, samples[0].Position);
            AssertClose(spline.Evaluate(0.71, EvaluateMode.Cached).Position, samples[samples.Length - 1].Position);
            for (var i = 0; i < samples.Length; i++) AssertClose(spline.Evaluate(user.UnclipPercent(samples[i].Percent), EvaluateMode.Cached).Position, samples[i].Position);
            var inside = 0;
            var parameters = spline.Native.SampleParameters;
            for (var i = 0; i < parameters.Length; i++)
            {
                if (parameters[i] > 0.23 && parameters[i] < 0.71) inside++;
            }
            Assert.That(samples.Length, Is.EqualTo(inside + 2));
            Assert.That(user.ClipPercent(0.47), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(user.UnclipPercent(0.5), Is.EqualTo(0.47).Within(1e-9));
            AssertClose(spline.EvaluatePosition(0.47), user.EvaluatePosition(0.5), 1e-5f);
            Assert.That(user.CalculateLength(), Is.EqualTo(spline.CalculateLength(0.23, 0.71)).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator FullClipTravelWrapsOnClosedSplinesAndClampsOnOpenOnes()
        {
            var spline = CreateSpline("Ring", Ring(8, 10f), true);
            var user = CreateUser(spline);
            yield return null;
            var length = spline.Length;
            var forward = user.Travel(0.9, length * 0.2f, out var moved);
            Assert.That(forward, Is.EqualTo(spline.Travel(0.9, length * 0.2f)).Within(1e-6));
            Assert.That(forward, Is.EqualTo(0.1).Within(0.02));
            Assert.That(moved, Is.EqualTo(length * 0.2f).Within(1e-3f));
            var backward = user.Travel(0.1, length * 0.2f, out moved, Direction.Backward);
            Assert.That(backward, Is.EqualTo(spline.Travel(0.1, length * 0.2f, Direction.Backward)).Within(1e-6));
            Assert.That(backward, Is.EqualTo(0.9).Within(0.02));
            Assert.That(moved, Is.EqualTo(length * 0.2f).Within(1e-3f));
            Assert.That(user.Travel(0.25, length * 2f), Is.EqualTo(0.25).Within(1e-5));
            spline.Closed = false;
            yield return null;
            var open = spline.Length;
            Assert.That(user.Travel(0.9, open, out moved), Is.EqualTo(1.0));
            Assert.That(moved, Is.EqualTo(spline.CalculateLength(0.9, 1.0)).Within(1e-3f));
            Assert.That(user.Travel(0.1, open, Direction.Backward), Is.EqualTo(0.0));
            Assert.That(user.Travel(0.9, -open, out moved), Is.EqualTo(0.0));
            spline.Travel(0.9, -open, out var expected);
            Assert.That(moved, Is.EqualTo(expected).Within(1e-3f));
            Assert.That(moved, Is.LessThan(0f));
        }

        [UnityTest]
        public IEnumerator WrappedClipRangeWalksThroughTheSeam()
        {
            var spline = CreateSpline("Ring", Ring(8, 10f), true);
            var user = CreateUser(spline);
            user.SetClipRange(0.8, 0.3);
            yield return null;
            yield return null;
            AssertMonotonicClipSamples(user);
            var samples = user.BuiltSamples;
            AssertClose(spline.Evaluate(0.8, EvaluateMode.Cached).Position, samples[0].Position);
            AssertClose(spline.Evaluate(0.3, EvaluateMode.Cached).Position, samples[samples.Length - 1].Position);
            for (var i = 0; i < samples.Length; i++) AssertClose(spline.Evaluate(user.UnclipPercent(samples[i].Percent), EvaluateMode.Cached).Position, samples[i].Position);
            for (var i = 1; i < samples.Length; i++) Assert.That(math.distance(samples[i].Position, samples[i - 1].Position), Is.GreaterThan(1e-4f), $"duplicate at {i}");
            AssertClose(spline.EvaluatePosition(0.05), user.EvaluatePosition(0.5), 1e-4f);
            var expectedLength = spline.CalculateLength(0.8, 1.0) + spline.CalculateLength(0.0, 0.3);
            Assert.That(user.CalculateLength(), Is.EqualTo(expectedLength).Within(1e-2f));
            var middle = user.Travel(0.0, expectedLength * 0.5f, out var moved);
            Assert.That(moved, Is.EqualTo(expectedLength * 0.5f).Within(1e-3f));
            Assert.That(user.CalculateLength(0.0, middle), Is.EqualTo(expectedLength * 0.5f).Within(1e-2f));
            Assert.That(user.Travel(middle, expectedLength, out moved), Is.EqualTo(1.0));
            Assert.That(moved, Is.EqualTo(expectedLength * 0.5f).Within(1e-2f));
            Assert.That(user.Travel(middle, expectedLength, out moved, Direction.Backward), Is.EqualTo(0.0));
            Assert.That(moved, Is.EqualTo(expectedLength * 0.5f).Within(1e-2f));
            var target = spline.EvaluatePosition(0.9) + new float3(0f, 2f, 0f);
            var projected = user.Project(target);
            Assert.That(user.UnclipPercent(projected.Percent), Is.EqualTo(0.9).Within(1e-3));
            var outside = user.Project(spline.EvaluatePosition(0.55));
            Assert.That(math.abs(outside.Percent - 0.5), Is.EqualTo(0.5).Within(1e-6));
            user.SetClipRange(0.4, 0.1);
            spline.Closed = false;
            yield return null;
            Assert.That(user.CalculateLength(), Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator ModifiersShapeTheSamplesAndTheCustomHookRunsLast()
        {
            var spline = CreateSpline("Spline", Wave(10));
            var user = CreateUser(spline);
            var reference = CreateUser(spline);
            user.CustomSizeOffset = 0.25f;
            user.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(0f, 2f)) };
            user.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.0, 1.0), 3f) };
            user.ColorModifier.Keys = new[] { new ColorKey(new ModifierRegion(0.0, 1.0), Color.red) };
            yield return null;
            yield return null;
            Assert.That(user.SampleCount, Is.EqualTo(reference.SampleCount));
            Assert.That(user.CustomModifications, Is.EqualTo(1));
            for (var i = 0; i < user.SampleCount; i++)
            {
                user.GetSample(i, out var modified);
                reference.GetSample(i, out var plain);
                AssertClose(plain.Position + plain.Up * 2f, modified.Position);
                Assert.That(modified.Size, Is.EqualTo(plain.Size + 3.25f).Within(1e-5f));
                Assert.That(modified.Color, Is.EqualTo(Color.red));
            }
            var builds = user.Builds;
            user.SizeModifier.Keys[0].Size = 1f;
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds));
            user.SizeModifier.SetDirty();
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 1));
            user.GetSample(3, out var resized);
            reference.GetSample(3, out var original);
            Assert.That(resized.Size, Is.EqualTo(original.Size + 1.25f).Within(1e-5f));
            user.OffsetModifier.Blend = 0.5f;
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 2));
            user.GetSample(3, out var halved);
            AssertClose(original.Position + original.Up, halved.Position);
            var sample = reference.Evaluate(0.4);
            var copy = sample;
            user.ModifySample(ref copy);
            AssertClose(sample.Position + sample.Up, copy.Position);
            Assert.That(copy.Size, Is.EqualTo(sample.Size + 1f).Within(1e-5f));
            user.SkipSamples = true;
            user.Rebuild();
            yield return null;
            yield return null;
            Assert.That(user.SampleCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MovingALookAtTargetRebuildsTheUser()
        {
            var spline = CreateSpline("Spline", Wave(10));
            var user = CreateUser(spline);
            var target = Create("Target").transform;
            target.position = new Vector3(5f, 30f, 0f);
            user.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.0, 1.0), target) };
            yield return null;
            yield return null;
            var builds = user.Builds;
            user.GetSample(4, out var sample);
            AssertClose(math.normalize((float3)target.position - sample.Position), sample.Forward);
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds));
            target.position = new Vector3(-5f, -30f, 10f);
            yield return null;
            yield return null;
            Assert.That(user.Builds, Is.EqualTo(builds + 1));
            user.GetSample(4, out sample);
            AssertClose(math.normalize((float3)target.position - sample.Position), sample.Forward);
        }

        [UnityTest]
        public IEnumerator NodeMovedByItsTransformMovesBothSplinesInTheSameFrame()
        {
            var first = CreateSpline("First", Wave(6));
            var second = CreateSpline("Second", Wave(6, 2f, 1.3f));
            second.transform.position = new Vector3(0f, 0f, 5f);
            var node = Create("Node").AddComponent<SplineNode>();
            node.transform.position = new Vector3(3f, 3f, 3f);
            node.AddConnection(first, 2);
            node.AddConnection(second, 4);
            AssertClose(new float3(3f, 3f, 3f), first.GetPointPosition(2));
            AssertClose(new float3(3f, 3f, 3f), second.GetPointPosition(4));
            yield return null;
            var probe = CreateProbe();
            var target = new Vector3(-2f, 8f, 1f);
            var moved = false;
            var lateFirst = float3.zero;
            var lateSecond = float3.zero;
            var lateEvaluate = float3.zero;
            probe.OnUpdate = () =>
            {
                if (moved) return;
                moved = true;
                node.transform.position = target;
            };
            probe.OnLateUpdate = () =>
            {
                if (!moved || math.any(lateFirst != float3.zero)) return;
                lateFirst = first.GetPointPosition(2);
                lateSecond = second.GetPointPosition(4);
                lateEvaluate = second.NativeHandle.EvaluatePosition(second.GetPointPercent(4));
            };
            yield return null;
            yield return null;
            AssertClose(target, lateFirst);
            AssertClose(target, lateSecond);
            AssertClose(target, lateEvaluate);
            var point = new float3(7f, -1f, 2f);
            first.SetPointPosition(2, point);
            AssertClose(point, node.transform.position);
            AssertClose(point, second.GetPointPosition(4));
            AssertClose(point, second.EvaluatePosition(second.GetPointPercent(4)));
        }

        [UnityTest]
        public IEnumerator NodeBindingsSurviveInsertAndRemove()
        {
            var first = CreateSpline("First", Wave(6));
            var second = CreateSpline("Second", Wave(6, 2f, 1.3f));
            var node = Create("Node").AddComponent<SplineNode>();
            node.AddConnection(first, 3);
            node.AddConnection(second, 1);
            yield return null;
            first.InsertPoint(1, new ControlPoint(new float3(0.5f, 9f, 0f)));
            Assert.That(first.GetNode(4), Is.SameAs(node));
            Assert.That(first.GetNode(3), Is.Null);
            first.InsertPoint(5, new ControlPoint(new float3(20f, 9f, 0f)));
            Assert.That(first.GetNode(4), Is.SameAs(node));
            first.RemovePoint(0);
            Assert.That(first.GetNode(3), Is.SameAs(node));
            node.transform.position = new Vector3(1f, 2f, 3f);
            yield return null;
            yield return null;
            AssertClose(new float3(1f, 2f, 3f), first.GetPointPosition(3));
            AssertClose(new float3(1f, 2f, 3f), second.GetPointPosition(1));
            second.RemovePoint(1);
            Assert.That(node.ConnectionCount, Is.EqualTo(1));
            Assert.That(second.GetNode(1), Is.Null);
            Object.DestroyImmediate(first.gameObject);
            Assert.That(node.ConnectionCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator SixtyFramesWithUsersModifiersAndTriggersDoNotAllocate()
        {
            var splines = new SplineContainer[10];
            for (var i = 0; i < splines.Length; i++)
            {
                splines[i] = CreateSpline("Spline", Wave(i < 2 ? 400 : 16, 1f, i), i == 9);
                var group = splines[i].AddMarkerGroup("Group");
                for (var k = 0; k < 4; k++) group.AddTrigger(0.2 * k + 0.1, (TriggerType)(k % 3));
            }
            var target = Create("Target").transform;
            var crossings = 0;
            UnityEngine.Events.UnityAction counter = () => crossings++;
            UnityEngine.Events.UnityAction<SplineConsumer> userCounter = user => crossings++;
            for (var i = 0; i < splines.Length; i++)
            {
                splines[i].GetMarkerGroup(0).GetTrigger(0).AddListener(counter);
                splines[i].GetMarkerGroup(0).GetTrigger(1).AddListener(userCounter);
            }
            var users = new SplineConsumerProbe[50];
            for (var i = 0; i < users.Length; i++)
            {
                var user = CreateUser(splines[i % splines.Length], (UpdateMethod)(i % 3));
                user.RunEveryTick = i % 2 == 0;
                user.SetClipRange(i % 9 == 0 ? 0.7 : 0.1, i % 9 == 0 ? 0.2 : 0.9);
                user.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.2, 0.6, 0.25f, 0.75f), new float2(1f, 0.5f)) };
                user.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.1, 0.5), new float3(0f, 30f, 0f)), new RotationKey(new ModifierRegion(0.5, 0.9), target) };
                user.ColorModifier.Keys = new[] { new ColorKey(new ModifierRegion(0.0, 1.0), Color.green, ColorModifierMode.Multiply) };
                user.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.3, 0.4), -0.5f) };
                users[i] = user;
            }
            var probe = CreateProbe();
            var frame = 0;
            var allocateOnce = false;
            var sanity = 0;
            object garbage = null;
            var buildsBefore = 0;
            var runsBefore = 0;
            var window = new FrameAllocationWindow();
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                if (allocateOnce) garbage = new object[16];
                for (var i = 0; i < splines.Length; i++)
                {
                    splines[i].SetPointPosition(frame % 5 + 1, new float3(frame % 7, i, 1f));
                    var start = (frame % 10) * 0.1;
                    splines[i].CheckTriggers(start, start + 0.1);
                    splines[i].CheckTriggers(0, start + 0.1, start, users[i]);
                }
                splines[3].InsertPoint(2, new ControlPoint(new float3(1.5f, frame % 4, 0f)));
                splines[3].RemovePoint(2);
                target.position = new Vector3(frame % 3, 4f, 0f);
                for (var i = 0; i < users.Length; i += 5) users[i].Rebuild();
                users[7].GetSample(3, out _);
                SplineSystem.Step(UpdateMode.FixedUpdate);
                SplineSystem.Step(UpdateMode.Update);
                SplineSystem.Step(UpdateMode.LateUpdate);
                var blocks = window.End();
                if (allocateOnce)
                {
                    allocateOnce = false;
                    sanity = blocks;
                }
            };
            for (var i = 0; i < 30; i++) yield return null;
            allocateOnce = true;
            yield return null;
            Assert.That(sanity, Is.GreaterThan(0));
            Assert.That(garbage, Is.Not.Null);
            using var recorder = new ProfilerRecorder(ProfilerCategory.Memory, "GC.Alloc", 128, ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            for (var i = 0; i < users.Length; i++)
            {
                buildsBefore += users[i].Builds;
                runsBefore += users[i].Runs;
            }
            var crossingsBefore = crossings;
            recorder.Start();
            yield return window.Measure();
            recorder.Stop();
            var builds = -buildsBefore;
            var runs = -runsBefore;
            for (var i = 0; i < users.Length; i++)
            {
                builds += users[i].Builds;
                runs += users[i].Runs;
            }
            Debug.Log($"[perf] playmode-user-frame-gc-alloc-count-editor-noise-included {SumCounts(recorder)} allocations/{recorder.Count} frames");
            Debug.Log($"[perf] playmode-user-work-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames, {builds} builds, {runs} runs, {crossings - crossingsBefore} crossings");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(builds, Is.GreaterThanOrEqualTo(window.MeasuredFrames * users.Length));
            Assert.That(runs, Is.GreaterThanOrEqualTo(window.MeasuredFrames * users.Length / 2));
            Assert.That(crossings - crossingsBefore, Is.GreaterThan(0));
            window.AssertNoAllocation();
        }

        static long SumCounts(ProfilerRecorder recorder)
        {
            long sum = 0;
            for (var i = 0; i < recorder.Count; i++) sum += recorder.GetSample(i).Count;
            return sum;
        }
    }
}
