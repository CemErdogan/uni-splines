using NUnit.Framework;
using Unity.Collections;
using Unity.Entities;
using Unity.Entities.Serialization;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace UniSplines.Tests
{
    public class BakedSplineTests : EntitiesTestBase
    {
        [Test]
        public void BakingProducesBlobAndFollower()
        {
            var container = CreateContainer(RandomPoints(3, 7), SplineType.Bezier, false);
            container.SampleMode = SampleMode.Uniform;
            container.FrameMode = FrameMode.MinimalTwist;
            container.ValueEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            var follower = Create("Follower").AddComponent<SplineMover>();
            follower.Spline = container;
            follower.Speed = 4.5f;
            follower.Wrap = FollowWrap.PingPong;
            follower.Direction = Direction.Backward;
            follower.SetClipRange(0.2, 0.9);
            follower.StartPosition = 0.25;
            follower.Motion.Offset = new float2(0.5f, -1f);
            using var bakingWorld = new World("UniSplines Baking Test");
            var store = new BlobAssetStore(128);
            try
            {
                BakingUtilityAccess.Bake(bakingWorld, new[] { container.gameObject, follower.gameObject }, store);
                var manager = bakingWorld.EntityManager;
                using var splineQuery = manager.CreateEntityQuery(typeof(BakedSpline));
                Assert.That(splineQuery.CalculateEntityCount(), Is.EqualTo(1));
                var splineEntity = splineQuery.GetSingletonEntity();
                Assert.That(manager.HasComponent<SplineRef>(splineEntity), Is.False);
                Assert.That(manager.HasComponent<LocalTransform>(splineEntity), Is.True);
                ref var blob = ref manager.GetComponentData<BakedSpline>(splineEntity).Blob.Value;
                Assert.That(blob.Points.Length, Is.EqualTo(container.PointCount));
                for (var i = 0; i < blob.Points.Length; i++) Assert.That(blob.Points[i].Equals(container.GetPoint(i, SplineSpace.Local)), Is.True);
                Assert.That(blob.Type, Is.EqualTo(SplineType.Bezier));
                Assert.That(blob.SampleMode, Is.EqualTo(SampleMode.Uniform));
                Assert.That(blob.FrameMode, Is.EqualTo(FrameMode.MinimalTwist));
                Assert.That(blob.LocalSpace, Is.EqualTo(1));
                Assert.That(blob.ValueEase.Length, Is.EqualTo(64));
                Assert.That(blob.NormalEase.Length, Is.EqualTo(0));
                using var followQuery = manager.CreateEntityQuery(typeof(SplineFollow), typeof(LocalTransform));
                Assert.That(followQuery.CalculateEntityCount(), Is.EqualTo(1));
                var follow = followQuery.GetSingleton<SplineFollow>();
                Assert.That(follow.Spline, Is.EqualTo(splineEntity));
                Assert.That(follow.Speed, Is.EqualTo(4.5f));
                Assert.That(follow.Wrap, Is.EqualTo(FollowWrap.PingPong));
                Assert.That(follow.Direction, Is.EqualTo(-1));
                Assert.That(follow.ClipFrom, Is.EqualTo(0.2));
                Assert.That(follow.ClipTo, Is.EqualTo(0.9));
                Assert.That(follow.Offset, Is.EqualTo(new float2(0.5f, -1f)));
                var expected = StartDistance(container.Native, 0.2, 0.9, 0.25);
                Assert.That(follow.Distance, Is.EqualTo(expected).Within(1e-9));
                Assert.That(follow.Distance, Is.GreaterThan(0.0));
            }
            finally
            {
                store.Dispose();
            }
        }

        [Test]
        public void TimeModeFollowerBakesDuration()
        {
            var container = CreateContainer(RandomPoints(5, 5), SplineType.CatmullRom, false);
            var follower = Create("Follower").AddComponent<SplineMover>();
            follower.Spline = container;
            follower.FollowMode = FollowMode.Time;
            follower.Duration = 4f;
            using var bakingWorld = new World("UniSplines Baking Test");
            var store = new BlobAssetStore(128);
            try
            {
                BakingUtilityAccess.Bake(bakingWorld, new[] { container.gameObject, follower.gameObject }, store);
                using var followQuery = bakingWorld.EntityManager.CreateEntityQuery(typeof(SplineFollow));
                var follow = followQuery.GetSingleton<SplineFollow>();
                Assert.That(follow.Duration, Is.EqualTo(4f));
                Assert.That(follow.Speed, Is.EqualTo(0f));
                Assert.That(follow.ClipLength, Is.EqualTo(container.Native.Length).Within(1e-3));
            }
            finally
            {
                store.Dispose();
            }
        }

        [Test]
        public void FollowerUnderLocalContainerBakesInWorldSpace()
        {
            var container = CreateContainer(RandomPoints(15, 5), SplineType.CatmullRom, false);
            var follower = Create("Follower").AddComponent<SplineMover>();
            follower.transform.SetParent(container.transform, false);
            follower.Spline = container;
            using var bakingWorld = new World("UniSplines Baking Test");
            var store = new BlobAssetStore(128);
            try
            {
                BakingUtilityAccess.Bake(bakingWorld, new[] { container.gameObject }, store);
                var manager = bakingWorld.EntityManager;
                using var splineQuery = manager.CreateEntityQuery(typeof(BakedSpline));
                Assert.That(manager.HasComponent<LocalTransform>(splineQuery.GetSingletonEntity()), Is.True);
                using var followQuery = manager.CreateEntityQuery(typeof(SplineFollow), typeof(LocalTransform));
                Assert.That(followQuery.CalculateEntityCount(), Is.EqualTo(1));
                Assert.That(manager.HasComponent<Parent>(followQuery.GetSingletonEntity()), Is.False);
            }
            finally
            {
                store.Dispose();
            }
        }

        [Test]
        public void NonBatchableFollowerIsNotBaked()
        {
            var container = CreateContainer(RandomPoints(7, 5), SplineType.CatmullRom, false);
            var plain = Create("Plain").AddComponent<SplineMover>();
            plain.Spline = container;
            var unfaced = Create("Unfaced").AddComponent<SplineMover>();
            unfaced.Spline = container;
            unfaced.ApplyDirectionRotation = false;
            var rotated = Create("Rotated").AddComponent<SplineMover>();
            rotated.Spline = container;
            rotated.Motion.RotationOffset = new float3(0f, 90f, 0f);
            Assert.That(SplineMoverBaker.IsBatchable(plain), Is.True);
            Assert.That(SplineMoverBaker.IsBatchable(unfaced), Is.False);
            Assert.That(SplineMoverBaker.IsBatchable(rotated), Is.False);
            using var bakingWorld = new World("UniSplines Baking Test");
            var store = new BlobAssetStore(128);
            try
            {
                BakingUtilityAccess.Bake(bakingWorld, new[] { container.gameObject, plain.gameObject, unfaced.gameObject, rotated.gameObject }, store);
                using var followQuery = bakingWorld.EntityManager.CreateEntityQuery(typeof(SplineFollow));
                Assert.That(followQuery.CalculateEntityCount(), Is.EqualTo(1));
            }
            finally
            {
                store.Dispose();
            }
        }

        [Test]
        public void DisabledContainerStillResolvesStartDistance()
        {
            var container = CreateContainer(RandomPoints(9, 6), SplineType.Bezier, false);
            var follower = Create("Follower").AddComponent<SplineMover>();
            follower.Spline = container;
            follower.StartPosition = 0.6;
            var expected = StartDistance(container.Native, 0.0, 1.0, 0.6);
            container.enabled = false;
            using var bakingWorld = new World("UniSplines Baking Test");
            var store = new BlobAssetStore(128);
            try
            {
                BakingUtilityAccess.Bake(bakingWorld, new[] { container.gameObject, follower.gameObject }, store);
                using var followQuery = bakingWorld.EntityManager.CreateEntityQuery(typeof(SplineFollow));
                Assert.That(followQuery.GetSingleton<SplineFollow>().Distance, Is.EqualTo(expected).Within(1e-6));
            }
            finally
            {
                store.Dispose();
            }
        }

        [Test]
        public unsafe void BakedWorldSurvivesSerialization()
        {
            var container = CreateContainer(RandomPoints(67, 6), SplineType.CatmullRom, true);
            var follower = Create("Follower").AddComponent<SplineMover>();
            follower.Spline = container;
            follower.Speed = 6f;
            follower.Wrap = FollowWrap.Loop;
            var store = new BlobAssetStore(128);
            var writer = new MemoryBinaryWriter();
            object[] references;
            try
            {
                using (var bakingWorld = new World("UniSplines Baking Test"))
                {
                    BakingUtilityAccess.Bake(bakingWorld, new[] { container.gameObject, follower.gameObject }, store);
                    SerializeUtility.SerializeWorld(bakingWorld.EntityManager, writer, out references);
                }
                using var loaded = new World("UniSplines Loaded Test");
                var reader = new MemoryBinaryReader(writer.Data, writer.Length);
                var transaction = loaded.EntityManager.BeginExclusiveEntityTransaction();
                SerializeUtility.DeserializeWorld(transaction, reader, references);
                loaded.EntityManager.EndExclusiveEntityTransaction();
                reader.Dispose();
                DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(loaded, typeof(SplineMirrorSystem), typeof(BakedSplineSystem), typeof(SplineFollowSystem));
                loaded.SetTime(new Unity.Core.TimeData(0.5, 0.5f));
                loaded.Update();
                var manager = loaded.EntityManager;
                manager.CompleteAllTrackedJobs();
                using var splineQuery = manager.CreateEntityQuery(typeof(BakedSpline), typeof(SplineRef));
                var spline = splineQuery.GetSingleton<SplineRef>().Spline;
                Assert.That(spline.IsCreated, Is.True);
                for (var i = 0; i <= 20; i++) Assert.That(math.distance(spline.EvaluatePosition(i / 20.0), container.Native.EvaluatePosition(i / 20.0)), Is.LessThan(1e-5f));
                using var followQuery = manager.CreateEntityQuery(typeof(SplineFollow), typeof(LocalTransform));
                Assert.That(followQuery.GetSingleton<SplineFollow>().Distance, Is.EqualTo(3.0).Within(1e-4));
            }
            finally
            {
                writer.Dispose();
                store.Dispose();
            }
        }

        [TestCase(SplineType.CatmullRom, false, SampleMode.Parametric)]
        [TestCase(SplineType.Bezier, true, SampleMode.Uniform)]
        [TestCase(SplineType.BSpline, false, SampleMode.Adaptive)]
        [TestCase(SplineType.Linear, true, SampleMode.Uniform)]
        public void BlobSplineEvaluatesLikeContainer(SplineType type, bool closed, SampleMode mode)
        {
            var container = CreateContainer(RandomPoints(11, 9), type, closed);
            container.SampleMode = mode;
            container.FrameMode = FrameMode.MinimalTwist;
            container.NormalEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            container.ValueEase = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            container.RebuildImmediate();
            var entity = CreateBakedSpline(container);
            Step();
            var baked = SplineOf(entity);
            var original = container.Native;
            Assert.That(baked.IsCreated, Is.True);
            Assert.That(baked.Length, Is.EqualTo(original.Length).Within(1e-5f * original.Length));
            Assert.That(baked.SampleCount, Is.EqualTo(original.SampleCount));
            for (var i = 0; i <= 200; i++)
            {
                var t = i / 200.0;
                var a = original.Evaluate(t);
                var b = baked.Evaluate(t);
                Assert.That(math.distance(a.Position, b.Position), Is.LessThan(1e-5f), $"t={t}");
                Assert.That(math.distance(a.Up, b.Up), Is.LessThan(1e-5f), $"t={t}");
                Assert.That(math.abs(a.Size - b.Size), Is.LessThan(1e-5f), $"t={t}");
            }
        }

        [Test]
        public void LocalToWorldMovesLocalSpline()
        {
            var container = CreateContainer(RandomPoints(13, 6), SplineType.CatmullRom, false);
            var entity = CreateBakedSpline(container);
            Manager.AddComponentData(entity, new LocalToWorld { Value = container.transform.localToWorldMatrix });
            Step();
            Assert.That(math.distance(SplineOf(entity).EvaluatePosition(0.3), container.Native.EvaluatePosition(0.3)), Is.LessThan(1e-5f));
            container.transform.SetPositionAndRotation(new Vector3(-5f, 2f, 7f), Quaternion.Euler(-20f, 60f, 10f));
            container.RebuildImmediate();
            Manager.SetComponentData(entity, new LocalToWorld { Value = container.transform.localToWorldMatrix });
            Step();
            for (var i = 0; i <= 20; i++)
            {
                var t = i / 20.0;
                Assert.That(math.distance(SplineOf(entity).EvaluatePosition(t), container.Native.EvaluatePosition(t)), Is.LessThan(1e-4f), $"t={t}");
            }
        }

        [Test]
        public void DestroyingEntitiesReleasesSplines()
        {
            var baseline = BakedSplineSystem.LiveCount;
            var container = CreateContainer(RandomPoints(17, 5), SplineType.CatmullRom, false);
            var first = CreateBakedSpline(container);
            var second = CreateBakedSpline(container);
            CreateBakedSpline(container);
            Step();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline + 3));
            Manager.DestroyEntity(first);
            Step();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline + 2));
            var cleanups = Manager.CreateEntityQuery(typeof(BakedSplineCleanup));
            Assert.That(cleanups.CalculateEntityCount(), Is.EqualTo(2));
            cleanups.Dispose();
            Manager.RemoveComponent<BakedSpline>(second);
            Step();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline + 1));
            Assert.That(SplineOf(second).IsCreated, Is.False);
            DisposeWorld();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline));
        }

        [Test]
        public void DisposingWorldReleasesDisabledSplines()
        {
            var baseline = BakedSplineSystem.LiveCount;
            var container = CreateContainer(RandomPoints(23, 5), SplineType.CatmullRom, false);
            var disabled = CreateBakedSpline(container);
            var prefab = CreateBakedSpline(container);
            Step();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline + 2));
            Manager.AddComponent<Disabled>(disabled);
            Manager.AddComponent<Prefab>(prefab);
            Step();
            DisposeWorld();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline));
        }

        [Test]
        public void DestroyingDisabledEntityReleasesSpline()
        {
            var baseline = BakedSplineSystem.LiveCount;
            var container = CreateContainer(RandomPoints(29, 5), SplineType.CatmullRom, false);
            var destroyed = CreateBakedSpline(container);
            var stripped = CreateBakedSpline(container);
            Step();
            Manager.AddComponent<Disabled>(destroyed);
            Manager.AddComponent<Disabled>(stripped);
            Manager.DestroyEntity(destroyed);
            Manager.RemoveComponent<BakedSpline>(stripped);
            Step();
            Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline));
        }

        [Test]
        public void ReplacedBlobRebuildsSpline()
        {
            var baseline = BakedSplineSystem.LiveCount;
            var first = CreateContainer(RandomPoints(31, 5), SplineType.CatmullRom, false);
            var second = CreateContainer(RandomPoints(37, 9), SplineType.CatmullRom, false);
            var entity = CreateBakedSpline(first);
            Step();
            Assert.That(SplineOf(entity).Length, Is.EqualTo(first.Native.Length).Within(1e-4f * first.Native.Length));
            var replacement = SplineBlob.Create(second, Allocator.Persistent);
            try
            {
                Manager.SetComponentData(entity, new BakedSpline { Blob = replacement });
                Step();
                Assert.That(SplineOf(entity).Length, Is.EqualTo(second.Native.Length).Within(1e-4f * second.Native.Length));
                Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline + 1));
                Step();
                Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline + 1));
                DisposeWorld();
                Assert.That(BakedSplineSystem.LiveCount, Is.EqualTo(baseline));
            }
            finally
            {
                replacement.Dispose();
            }
        }

        [Test]
        public void FollowerOnDestroyedSplineStops()
        {
            var container = CreateContainer(RandomPoints(19, 5), SplineType.CatmullRom, false);
            var spline = CreateBakedSpline(container);
            var follower = CreateFollower(new SplineFollow { Spline = spline, Speed = 2f, Direction = 1, ClipTo = 1.0 });
            Step();
            var distance = Manager.GetComponentData<SplineFollow>(follower).Distance;
            Manager.DestroyEntity(spline);
            Step();
            Step();
            Assert.That(Manager.GetComponentData<SplineFollow>(follower).Distance, Is.EqualTo(distance));
        }
    }
}
