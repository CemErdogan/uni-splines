using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class ConsumerLazyStorageTests : TracerTestBase
    {
        static readonly ModifierRegion Whole = new ModifierRegion(0.0, 1.0, 0f, 1f);

        static object Field(object target, System.Type type, string name)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            return field.GetValue(target);
        }

        static object ConsumerField(SplineConsumer consumer, string name)
        {
            return Field(consumer, typeof(SplineConsumer), name);
        }

        static void AssertNothingCreated(SplineMover follower)
        {
            Assert.That(ConsumerField(follower, "_offsetModifier"), Is.Null);
            Assert.That(ConsumerField(follower, "_rotationModifier"), Is.Null);
            Assert.That(ConsumerField(follower, "_colorModifier"), Is.Null);
            Assert.That(ConsumerField(follower, "_sizeModifier"), Is.Null);
            Assert.That(Field(follower, typeof(SplineMover), "_speedModifier"), Is.Null);
            Assert.That(Field(follower, typeof(SplineTracker), "_motion"), Is.Null);
            Assert.That(((NativeList<CurveSample>)ConsumerField(follower, "_samples")).IsCreated, Is.False);
            Assert.That(((NativeList<OffsetKey>)ConsumerField(follower, "_offsetKeys")).IsCreated, Is.False);
            Assert.That(((NativeList<RotationData>)ConsumerField(follower, "_rotationKeys")).IsCreated, Is.False);
            Assert.That(((NativeList<ColorKey>)ConsumerField(follower, "_colorKeys")).IsCreated, Is.False);
            Assert.That(((NativeList<SizeKey>)ConsumerField(follower, "_sizeKeys")).IsCreated, Is.False);
            Assert.That(((NativeList<SpeedKey>)Field(follower, typeof(SplineMover), "_speedKeys")).IsCreated, Is.False);
            Assert.That(follower.ModifierView == null, Is.True);
        }

        SplineNode Connect(SplineContainer a, int pointA, SplineContainer b, int pointB)
        {
            var node = Create("Node").AddComponent<SplineNode>();
            node.Type = NodeType.Free;
            node.transform.position = a.GetPointPosition(pointA);
            node.AddConnection(a, pointA);
            node.AddConnection(b, pointB);
            return node;
        }

        [Test]
        public void UnusedFollowerCreatesNoLazyStorage([Values] bool batched)
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var follower = CreateFollower(spline, 1f);
            follower.ForceComponentPath = !batched;
            Step(5);
            Assert.That(follower.IsBatched, Is.EqualTo(batched));
            Assert.That(Position(follower).x, Is.GreaterThan(0.01f));
            Assert.That(follower.ModifiedResult.Percent, Is.EqualTo(follower.Result.Percent));
            AssertNothingCreated(follower);
            follower.enabled = false;
            follower.enabled = true;
            Step(2);
            AssertNothingCreated(follower);
        }

        [Test]
        public void UnusedTrackersCreateNoModifierStorage()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var snapper = Create("Snapper").AddComponent<SplineSnapper>();
            snapper.Spline = spline;
            var anchor = Create("Anchor").AddComponent<SplineAnchor>();
            anchor.Spline = spline;
            Step(3);
            Assert.That(ConsumerField(snapper, "_offsetModifier"), Is.Null);
            Assert.That(ConsumerField(anchor, "_offsetModifier"), Is.Null);
            Assert.That(Field(snapper, typeof(SplineTracker), "_motion"), Is.Null);
            Assert.That(Field(anchor, typeof(SplineTracker), "_motion"), Is.Null);
            Assert.That(((NativeList<CurveSample>)ConsumerField(snapper, "_samples")).IsCreated, Is.False);
            Assert.That(((NativeList<OffsetKey>)ConsumerField(anchor, "_offsetKeys")).IsCreated, Is.False);
            Assert.That(snapper.ModifierView == null, Is.True);
            Assert.That(anchor.ModifierView == null, Is.True);
        }

        [Test]
        public void SampleListIsCreatedByTheFirstBuild()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var user = Create("User").AddComponent<SplineConsumerProbe>();
            Assert.That(((NativeList<CurveSample>)ConsumerField(user, "_samples")).IsCreated, Is.False);
            Assert.That(user.SampleCount, Is.EqualTo(0));
            user.Spline = spline;
            user.RebuildImmediate();
            Assert.That(user.SampleCount, Is.GreaterThan(1));
            user.GetSample(user.SampleCount - 1, out var last);
            AssertClose(new float3(10f, 0f, 0f), last.Position);
            user.Spline = null;
            user.RebuildImmediate();
            Assert.That(user.SampleCount, Is.EqualTo(0));
        }

        [Test]
        public void MotionWorksOnFirstUse([Values] bool batched)
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var follower = CreateFollower(spline, 0f);
            follower.ForceComponentPath = !batched;
            Step(3);
            Assert.That(math.all(follower.Motion.ApplyPosition), Is.True);
            Assert.That(math.all(follower.Motion.ApplyRotation), Is.True);
            Assert.That(math.any(follower.Motion.ApplyScale), Is.False);
            AssertClose(new float3(1f), follower.Motion.BaseScale);
            Step();
            AssertClose(follower.Result.Position, Position(follower));
            follower.Motion.Offset = new float2(0f, 2f);
            Step();
            Assert.That(math.distance(Position(follower), follower.Result.Position), Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void OffsetModifierWorksOnFirstUse([Values] bool batched)
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var follower = CreateFollower(spline, 0f);
            follower.ForceComponentPath = !batched;
            Step(3);
            Assert.That(follower.OffsetModifier.KeyCount, Is.EqualTo(0));
            Step();
            Assert.That(follower.ModifierView == null, Is.True);
            follower.OffsetModifier.AddKey(new OffsetKey(Whole, new float2(0f, 3f)));
            Step();
            Assert.That(follower.ModifierView != null, Is.True);
            Assert.That(math.distance(Position(follower), follower.Result.Position), Is.EqualTo(3f).Within(1e-4f));
            follower.OffsetModifier.RemoveKey(0);
            Step();
            AssertClose(follower.Result.Position, Position(follower));
        }

        [Test]
        public void RotationColorAndSizeModifiersWorkOnFirstUse()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var follower = CreateFollower(spline, 0f);
            follower.StartPosition = 0.5;
            Step(3);
            var plain = follower.Result;
            follower.SizeModifier.AddKey(new SizeKey(Whole, 0.5f));
            Assert.That(follower.ModifiedResult.Size, Is.Not.EqualTo(plain.Size).Within(1e-4f));
            follower.ColorModifier.AddKey(new ColorKey(Whole, Color.red));
            var color = follower.ModifiedResult.Color;
            Assert.That(color.r, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(color.g, Is.EqualTo(0f).Within(1e-4f));
            follower.RotationModifier.AddKey(new RotationKey(Whole, new float3(0f, 0f, 90f)));
            Assert.That(math.dot(follower.ModifiedResult.Up, plain.Up), Is.LessThan(0.1f));
            Step();
            Assert.That(math.dot(follower.transform.up, plain.Up), Is.LessThan(0.1f));
        }

        [Test]
        public void SpeedModifierWorksOnFirstUse([Values] bool batched)
        {
            var spline = CreateSpline(Line(101, 1f), false, SplineType.Linear);
            var plain = CreateFollower(spline, 2f);
            var fast = CreateFollower(spline, 2f);
            plain.ForceComponentPath = !batched;
            fast.ForceComponentPath = !batched;
            Step(3);
            var plainStart = plain.Distance;
            var fastStart = fast.Distance;
            fast.SpeedModifier.AddKey(new SpeedKey(Whole, 3f, SpeedModifierMode.Multiply));
            Step(10);
            var plainMoved = plain.Distance - plainStart;
            Assert.That(plainMoved, Is.GreaterThan(0.1));
            Assert.That(fast.Distance - fastStart, Is.EqualTo(plainMoved * 3.0).Within(1e-3));
            fast.SpeedModifier.RemoveKey(0);
            plainStart = plain.Distance;
            fastStart = fast.Distance;
            Step(10);
            Assert.That(fast.Distance - fastStart, Is.EqualTo(plain.Distance - plainStart).Within(1e-3));
        }

        [Test]
        public void TriggerCallbackCanMoveAnotherTracer()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var group = spline.AddMarkerGroup("Main");
            var log = new List<string>();
            var first = CreateFollower(spline, 0f);
            first.name = "first";
            var second = CreateFollower(spline, 0f);
            second.name = "second";
            first.UseTriggers = true;
            second.UseTriggers = true;
            var nested = false;
            group.AddTrigger(0.3, TriggerType.Both).AddListener((SplineConsumer user) =>
            {
                log.Add("a " + user.name);
                if (nested) return;
                nested = true;
                second.SetPercent(0.9, true);
            });
            group.AddTrigger(0.6, TriggerType.Both).AddListener((SplineConsumer user) => log.Add("b " + user.name));
            Step(2);
            first.SetPercent(0.9, true);
            Assert.That(log, Is.EqualTo(new[] { "a first", "a second", "b second", "b first" }));
        }

        [Test]
        public void NodeCallbackKeepsItsJunctionsWhenItMovesAnotherTracer()
        {
            var spline = CreateSpline(Line(8, 2f), false, SplineType.Linear);
            var branch = CreateSpline(Line(4, 2f), false, SplineType.Linear);
            Connect(spline, 2, branch, 0);
            Connect(spline, 5, branch, 3);
            var first = CreateFollower(spline, 0f);
            var second = CreateFollower(spline, 0f);
            Step(2);
            var outer = new List<int>();
            var inner = new List<int>();
            second.OnNode += (tracer, junctions) =>
            {
                for (var i = 0; i < junctions.Count; i++) inner.Add(junctions[i].PointIndex);
            };
            first.OnNode += (tracer, junctions) =>
            {
                var count = junctions.Count;
                second.SetPercent(0.5, false, true);
                Assert.That(junctions.Count, Is.EqualTo(count));
                for (var i = 0; i < junctions.Count; i++) outer.Add(junctions[i].PointIndex);
            };
            first.SetPercent(1.0, false, true);
            Assert.That(outer, Is.EqualTo(new[] { 2, 5 }));
            Assert.That(inner, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void InstantiatedFollowerKeepsItsSettings()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var root = Create("Root");
            var source = CreateFollower(spline, 1f);
            source.Motion.Offset = new float2(0f, 1.5f);
            source.OffsetModifier.AddKey(new OffsetKey(Whole, new float2(0f, 2f)));
            source.SpeedModifier.AddKey(new SpeedKey(Whole, 2f, SpeedModifierMode.Multiply));
            var clone = Object.Instantiate(source.gameObject, root.transform).GetComponent<SplineMover>();
            Assert.That(clone.Motion.Offset.y, Is.EqualTo(1.5f));
            Assert.That(clone.OffsetModifier.KeyCount, Is.EqualTo(1));
            Assert.That(clone.OffsetModifier.GetKey(0).Offset.y, Is.EqualTo(2f));
            Assert.That(clone.SpeedModifier.KeyCount, Is.EqualTo(1));
            Step(10);
            Assert.That(source.Distance, Is.GreaterThan(0.2));
            Assert.That(clone.Distance, Is.EqualTo(source.Distance).Within(1e-6));
            AssertClose(Position(source), Position(clone));
            Assert.That(math.distance(Position(clone), clone.Result.Position), Is.EqualTo(3.5f).Within(1e-4f));
            clone.OffsetModifier.RemoveKey(0);
            Step();
            Assert.That(math.distance(Position(clone), clone.Result.Position), Is.EqualTo(1.5f).Within(1e-4f));
        }

        [Test]
        public void InstantiatedUnusedFollowerWorks()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var root = Create("Root");
            var source = CreateFollower(spline, 1f);
            var clone = Object.Instantiate(source.gameObject, root.transform).GetComponent<SplineMover>();
            Step(5);
            Assert.That(clone.IsBatched, Is.True);
            Assert.That(clone.Distance, Is.EqualTo(source.Distance).Within(1e-6));
            AssertClose(Position(source), Position(clone));
            Assert.That(math.all(clone.Motion.ApplyPosition), Is.True);
            AssertClose(new float3(1f), clone.Motion.BaseScale);
            clone.Motion.Offset = new float2(0f, 2f);
            clone.SizeModifier.AddKey(new SizeKey(Whole, 0.25f));
            Step();
            Assert.That(math.distance(Position(clone), clone.Result.Position), Is.EqualTo(2f).Within(1e-4f));
            Assert.That(clone.ModifiedResult.Size, Is.Not.EqualTo(clone.Result.Size).Within(1e-4f));
        }

        [Test]
        public void UnusedFollowerSerializesTheDefaults()
        {
            var spline = CreateSpline(Line(11, 1f), false, SplineType.Linear);
            var follower = CreateFollower(spline, 1f);
            Step(2);
            var json = JsonUtility.ToJson(follower);
            var used = CreateFollower(spline, 1f);
            Assert.That(used.Motion.Offset.x, Is.EqualTo(0f));
            Assert.That(used.OffsetModifier.KeyCount + used.RotationModifier.KeyCount + used.ColorModifier.KeyCount + used.SizeModifier.KeyCount + used.SpeedModifier.KeyCount, Is.EqualTo(0));
            Assert.That(json, Is.EqualTo(JsonUtility.ToJson(used)));
            Assert.That(json, Does.Contain("\"_applyPosition\":{\"x\":true,\"y\":true,\"z\":true}"));
            Assert.That(json, Does.Contain("\"_offsetModifier\":{\"_keys\":[],\"_blend\":1.0}"));
        }

        [Test]
        public void SavedDataLoadsIntoTheFields()
        {
            const string saved = "{\"_speed\":2.0,\"_motion\":{\"_applyPosition\":{\"x\":true,\"y\":true,\"z\":true},\"_applyRotation\":{\"x\":true,\"y\":true,\"z\":true},\"_applyScale\":{\"x\":false,\"y\":false,\"z\":false},\"_offset\":{\"x\":0.0,\"y\":1.5},\"_rotationOffset\":{\"x\":0.0,\"y\":0.0,\"z\":0.0},\"_baseScale\":{\"x\":1.0,\"y\":1.0,\"z\":1.0},\"_is2D\":false,\"_retainLocalPosition\":false,\"_retainLocalRotation\":false,\"_velocityMode\":0},\"_offsetModifier\":{\"_keys\":[{\"Region\":{\"Start\":0.0,\"End\":1.0,\"CenterStart\":0.0,\"CenterEnd\":1.0,\"Blend\":1.0},\"Offset\":{\"x\":0.0,\"y\":2.0}}],\"_blend\":1.0},\"_speedModifier\":{\"_keys\":[{\"Region\":{\"Start\":0.0,\"End\":1.0,\"CenterStart\":0.0,\"CenterEnd\":1.0,\"Blend\":1.0},\"Value\":3.0,\"Mode\":1}],\"_blend\":1.0}}";
            var spline = CreateSpline(Line(101, 1f), false, SplineType.Linear);
            var plain = CreateFollower(spline, 2f);
            var holder = Create("Loaded");
            holder.SetActive(false);
            var loaded = holder.AddComponent<SplineMover>();
            JsonUtility.FromJsonOverwrite(saved, loaded);
            loaded.Spline = spline;
            holder.SetActive(true);
            Assert.That(loaded.Speed, Is.EqualTo(2f));
            Assert.That(loaded.Motion.Offset.y, Is.EqualTo(1.5f));
            Assert.That(loaded.OffsetModifier.KeyCount, Is.EqualTo(1));
            Assert.That(loaded.SpeedModifier.GetKey(0).Value, Is.EqualTo(3f));
            Step(10);
            Assert.That(plain.Distance, Is.GreaterThan(0.1));
            Assert.That(loaded.Distance, Is.EqualTo(plain.Distance * 3.0).Within(1e-3));
            Assert.That(math.distance(Position(loaded), loaded.Result.Position), Is.EqualTo(3.5f).Within(1e-4f));
        }
    }
}
