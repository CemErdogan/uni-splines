using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class HybridSplineTests : EntitiesTestBase
    {
        [Test]
        public void MirrorTracksLiveContainer()
        {
            var container = CreateContainer(RandomPoints(23, 6), SplineType.CatmullRom, false);
            var entity = SplineContainerLink.CreateEntity(Manager, container);
            Step();
            Assert.That(SplineOf(entity).IsCreated, Is.True);
            Assert.That(math.distance(SplineOf(entity).EvaluatePosition(0.5), container.Native.EvaluatePosition(0.5)), Is.EqualTo(0f));
            var moved = new float3(4f, 9f, -2f);
            container.SetPointPosition(2, moved);
            Step();
            var mirrored = SplineOf(entity);
            Assert.That(mirrored.Version, Is.EqualTo(container.Native.Version));
            Assert.That(math.distance(mirrored.EvaluateAtPoint(2).Position, moved), Is.LessThan(1e-4f));
            container.AddPoint(new ControlPoint(new float3(40f, 0f, 0f)));
            Step();
            Assert.That(SplineOf(entity).PointCount, Is.EqualTo(7));
            for (var i = 0; i <= 50; i++)
            {
                var t = i / 50.0;
                Assert.That(math.distance(SplineOf(entity).EvaluatePosition(t), container.EvaluatePosition(t)), Is.EqualTo(0f));
            }
        }

        [Test]
        public void MirrorClearsDisabledOrDestroyedContainer()
        {
            var container = CreateContainer(RandomPoints(29, 4), SplineType.CatmullRom, false);
            var entity = SplineContainerLink.CreateEntity(Manager, container);
            Step();
            Assert.That(SplineOf(entity).IsCreated, Is.True);
            container.enabled = false;
            Step();
            Assert.That(SplineOf(entity).IsCreated, Is.False);
            container.enabled = true;
            Step();
            Assert.That(SplineOf(entity).IsCreated, Is.True);
            UnityEngine.Object.DestroyImmediate(container);
            Step();
            Assert.That(SplineOf(entity).IsCreated, Is.False);
        }

        [Test]
        public void FollowersMoveOnHybridSpline()
        {
            var container = CreateContainer(RandomPoints(31, 5), SplineType.CatmullRom, false);
            var spline = SplineContainerLink.CreateEntity(Manager, container);
            var follower = CreateFollower(SplineFollow.Create(spline, 3f));
            for (var i = 0; i < 10; i++) Step();
            var follow = Manager.GetComponentData<SplineFollow>(follower);
            Assert.That(follow.Distance, Is.EqualTo(30.0 * Frame).Within(1e-5));
        }
    }
}
