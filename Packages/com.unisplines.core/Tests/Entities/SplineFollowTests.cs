using NUnit.Framework;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplineFollowTests : EntitiesTestBase
    {
        const int FollowerCount = 1000;
        const int Frames = 120;

        [Test]
        public void FollowersMatchMonoBehaviourFollowers()
        {
            var open = CreateContainer(RandomPoints(37, 8), SplineType.CatmullRom, false);
            var closed = CreateContainer(Ring(9, 12f), SplineType.Bezier, true);
            closed.SampleMode = SampleMode.Uniform;
            closed.RebuildImmediate();
            var splines = new[] { CreateBakedSpline(open), CreateBakedSpline(closed) };
            var containers = new[] { open, closed };
            var random = new Random(41);
            var followers = new SplineMover[FollowerCount];
            var entities = new Entity[FollowerCount];
            var speeds = new float[FollowerCount];
            for (var i = 0; i < FollowerCount; i++)
            {
                var which = i & 1;
                var container = containers[which];
                var speed = random.NextFloat(0.5f, 40f);
                var wrap = (FollowWrap)(i % 3);
                var direction = random.NextBool() ? Direction.Forward : Direction.Backward;
                var clipFrom = 0.0;
                var clipTo = 1.0;
                var kind = (i / 3) % 3;
                if (kind == 1)
                {
                    clipFrom = 0.15;
                    clipTo = 0.8;
                }
                else if (kind == 2 && which == 1)
                {
                    clipFrom = 0.7;
                    clipTo = 0.25;
                }
                var start = random.NextDouble();
                var offset = random.NextFloat2(-1f, 1f);
                var followerObject = Create("Follower");
                followerObject.SetActive(false);
                var follower = followerObject.AddComponent<SplineMover>();
                follower.Follow = false;
                follower.Spline = container;
                follower.Speed = speed;
                follower.Wrap = wrap;
                follower.Direction = direction;
                follower.SetClipRange(clipFrom, clipTo);
                follower.Motion.Offset = offset;
                followerObject.SetActive(true);
                follower.SetPercent(start);
                followers[i] = follower;
                speeds[i] = speed;
                entities[i] = CreateFollower(new SplineFollow
                {
                    Spline = splines[which],
                    Speed = speed,
                    Wrap = wrap,
                    Direction = (int)direction,
                    ClipFrom = clipFrom,
                    ClipTo = clipTo,
                    Offset = offset,
                    Distance = StartDistance(container.Native, clipFrom, clipTo, start)
                });
            }
            var worst = 0f;
            var worstAngle = 0f;
            for (var frame = 0; frame < Frames; frame++)
            {
                Step();
                for (var i = 0; i < FollowerCount; i++)
                {
                    followers[i].Move(speeds[i] * Frame);
                    var transform = Manager.GetComponentData<LocalTransform>(entities[i]);
                    var expected = followers[i].transform;
                    var error = math.distance((float3)expected.position, transform.Position);
                    worst = math.max(worst, error);
                    var expectedForward = (float3)(expected.rotation * UnityEngine.Vector3.forward);
                    worstAngle = math.max(worstAngle, math.distance(expectedForward, math.mul(transform.Rotation, new float3(0f, 0f, 1f))));
                }
            }
            UnityEngine.Debug.Log($"[accuracy] entities_follower_vs_monobehaviour max_position_error {worst:E2} max_forward_error {worstAngle:E2}");
            Assert.That(worst, Is.LessThan(1e-4f));
            Assert.That(worstAngle, Is.LessThan(1e-3f));
        }

        [TestCase(FollowWrap.Default, 4, 10f, 1)]
        [TestCase(FollowWrap.Default, 2, 6f, 1)]
        [TestCase(FollowWrap.Loop, 4, 2f, 1)]
        [TestCase(FollowWrap.Loop, 9, 7f, 1)]
        [TestCase(FollowWrap.PingPong, 4, 8f, -1)]
        [TestCase(FollowWrap.PingPong, 7, 1f, 1)]
        public void WrapModes(FollowWrap wrap, int steps, float expectedX, int expectedDirection)
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 0f)) };
            var container = CreateContainer(points, SplineType.Linear, false);
            container.Space = SplineSpace.World;
            container.transform.SetPositionAndRotation(UnityEngine.Vector3.zero, UnityEngine.Quaternion.identity);
            container.SetPoints(points, SplineSpace.World);
            container.RebuildImmediate();
            var spline = CreateBakedSpline(container);
            var follower = CreateFollower(new SplineFollow { Spline = spline, Speed = 3f, Wrap = wrap, Direction = 1, ClipTo = 1.0 });
            for (var i = 0; i < steps; i++) Step(1f);
            var follow = Manager.GetComponentData<SplineFollow>(follower);
            var position = Manager.GetComponentData<LocalTransform>(follower).Position;
            Assert.That(position.x, Is.EqualTo(expectedX).Within(1e-4f));
            Assert.That(follow.Direction, Is.EqualTo(expectedDirection));
        }

        [Test]
        public void BackwardDefaultStopsAtStart()
        {
            var container = CreateContainer(RandomPoints(43, 4), SplineType.CatmullRom, false);
            var spline = CreateBakedSpline(container);
            var follower = CreateFollower(new SplineFollow { Spline = spline, Speed = 5f, Direction = -1, Distance = 3.0, ClipTo = 1.0 });
            Step(1f);
            Assert.That(Manager.GetComponentData<SplineFollow>(follower).Distance, Is.EqualTo(0.0));
            Assert.That(math.distance(Manager.GetComponentData<LocalTransform>(follower).Position, container.Native.EvaluatePosition(0.0)), Is.LessThan(1e-4f));
        }

        [Test]
        public void TimeModeKeepsLapTimeWhenSplineScales()
        {
            var container = CreateContainer(RandomPoints(53, 6), SplineType.CatmullRom, false);
            var spline = CreateBakedSpline(container);
            float4x4 matrix = container.transform.localToWorldMatrix;
            Manager.AddComponentData(spline, new LocalToWorld { Value = matrix });
            var follower = CreateFollower(new SplineFollow { Spline = spline, Duration = 8f, Direction = 1, ClipTo = 1.0 });
            Step(1f);
            var length = (double)SplineOf(spline).Length;
            var version = SplineOf(spline).Version;
            Assert.That(Manager.GetComponentData<SplineFollow>(follower).Distance, Is.EqualTo(length / 8.0).Within(1e-4 * length));
            Manager.SetComponentData(spline, new LocalToWorld { Value = math.mul(matrix, float4x4.Scale(2f)) });
            Step(1f);
            Assert.That(SplineOf(spline).Version, Is.Not.EqualTo(version));
            Assert.That(SplineOf(spline).Length, Is.EqualTo(2.0 * length).Within(1e-3 * length));
            var follow = Manager.GetComponentData<SplineFollow>(follower);
            Assert.That(follow.Distance, Is.EqualTo(SplineOf(spline).Length * 2.0 / 8.0).Within(1e-3 * length));
            var position = Manager.GetComponentData<LocalTransform>(follower).Position;
            Assert.That(math.distance(position, SplineOf(spline).EvaluatePosition(SplineOf(spline).GetPercent(follow.Distance))), Is.LessThan(1e-3f));
        }

        [Test]
        public void WorldUpdateDoesNotAllocate()
        {
            var open = CreateContainer(RandomPoints(47, 6), SplineType.CatmullRom, false);
            var hybrid = CreateContainer(Ring(8, 5f), SplineType.CatmullRom, true);
            var baked = CreateBakedSpline(open);
            var mirrored = SplineContainerLink.CreateEntity(Manager, hybrid);
            for (var i = 0; i < 200; i++)
            {
                CreateFollower(new SplineFollow { Spline = (i & 1) == 0 ? baked : mirrored, Speed = 1f + i * 0.1f, Wrap = (FollowWrap)(i % 3), Direction = 1, ClipTo = 1.0 });
            }
            for (var i = 0; i < 5; i++) Step();
            TestDelegate update = StepOnce;
            StepOnce();
            NoAllocation.Assert(update);
        }

        void StepOnce()
        {
            Step();
        }
    }
}
