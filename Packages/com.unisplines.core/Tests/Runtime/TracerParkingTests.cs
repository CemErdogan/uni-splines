using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class TracerParkingTests : TracerTestBase
    {
        SplineMover Parked(SplineContainer spline, float speed = 2f)
        {
            var follower = CreateFollower(spline, speed, FollowWrap.Loop);
            Step(2);
            Assert.That(follower.IsBatched, Is.True);
            Assert.That(follower.IsParked, Is.True);
            return follower;
        }

        SplineContainer Straight()
        {
            return CreateSpline(Line(5, 5f), false, SplineType.Linear);
        }

        [Test]
        public void ParkedFollowerKeepsMovingInTheBatch()
        {
            var follower = Parked(Straight());
            var before = follower.Distance;
            Step(10);
            Assert.That(follower.Distance - before, Is.EqualTo(20.0 * Frame).Within(1e-5));
            AssertClose(follower.Result.Position, Position(follower));
            Assert.That(follower.IsParked, Is.True);
        }

        [Test]
        public void BatchedFollowerAppliesItsModifiers([Values] bool batched)
        {
            var follower = CreateFollower(Straight(), 2f);
            follower.ForceComponentPath = !batched;
            follower.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(0f, 2f)) };
            follower.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.0, 1.0), 1.5f) };
            follower.Motion.ApplyScale = new bool3(true);
            Step(5);
            Assert.That(follower.IsBatched, Is.EqualTo(batched));
            var result = follower.Result;
            var modified = follower.ModifiedResult;
            AssertClose(result.Position + result.Up * 2f, modified.Position);
            Assert.That(modified.Size, Is.EqualTo(result.Size + 1.5f).Within(1e-5f));
            AssertClose(modified.Position, Position(follower));
            AssertClose(new float3(modified.Size), follower.transform.localScale);
        }

        [Test]
        public void ModifierKeysWakeAParkedFollower()
        {
            var follower = Parked(Straight());
            follower.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(0f, 3f)) };
            Assert.That(follower.IsParked, Is.False);
            Step();
            var result = follower.Result;
            AssertClose(result.Position + result.Up * 3f, Position(follower));
            Step();
            Assert.That(follower.IsParked, Is.True);
            follower.OffsetModifier.Blend = 0.5f;
            Step();
            result = follower.Result;
            AssertClose(result.Position + result.Up * 1.5f, Position(follower));
            follower.OffsetModifier.Keys[0].Offset = new float2(0f, 1f);
            follower.OffsetModifier.SetDirty();
            Step();
            result = follower.Result;
            AssertClose(result.Position + result.Up * 0.5f, Position(follower));
        }

        [Test]
        public void LookAtTargetsKeepAFollowerTicking()
        {
            var follower = CreateFollower(Straight(), 1f);
            var target = Create("Target").transform;
            target.position = new Vector3(3f, 10f, 0f);
            follower.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.0, 1.0), target) };
            Step(3);
            Assert.That(follower.IsBatched, Is.True);
            Assert.That(follower.IsParked, Is.False);
            target.position = new Vector3(3f, -10f, 0f);
            Step();
            var toTarget = math.normalize((float3)target.position - Position(follower));
            Assert.That(math.dot((float3)(follower.transform.rotation * Vector3.forward), toTarget), Is.GreaterThan(0.999f));
        }

        [Test]
        public void MotionSettingsWakeAParkedFollower()
        {
            var follower = Parked(Straight());
            follower.Motion.Offset = new float2(0f, 4f);
            Assert.That(follower.IsParked, Is.False);
            Step();
            var result = follower.Result;
            AssertClose(result.Position + result.Up * 4f, Position(follower));
        }

        [Test]
        public void ClipAndSplineChangesWakeAParkedFollower()
        {
            var spline = Straight();
            var follower = Parked(spline);
            follower.Follow = false;
            follower.SetPercent(0.5);
            follower.SetClipRange(0.5, 1.0);
            Assert.That(follower.IsParked, Is.False);
            Step();
            Assert.That(follower.Result.Position.x, Is.GreaterThanOrEqualTo(10f - 1e-3f));
            AssertClose(follower.Result.Position, Position(follower));
            var other = CreateSpline(new[] { new ControlPoint(new float3(0f, 0f, 7f)), new ControlPoint(new float3(4f, 0f, 7f)) }, false, SplineType.Linear);
            Step(2);
            Assert.That(follower.IsParked, Is.True);
            follower.Spline = other;
            Step();
            Assert.That(follower.Result.Position.z, Is.EqualTo(7f).Within(1e-4f));
            AssertClose(follower.Result.Position, Position(follower));
        }

        [Test]
        public void PathChangesWakeAParkedFollower()
        {
            var follower = Parked(Straight());
            follower.PhysicsMode = PhysicsMode.Rigidbody;
            Step();
            Assert.That(follower.IsBatched, Is.False);
            follower.PhysicsMode = PhysicsMode.Transform;
            Step(2);
            Assert.That(follower.IsParked, Is.True);
            follower.ForceComponentPath = true;
            Step();
            Assert.That(follower.IsBatched, Is.False);
            follower.ForceComponentPath = false;
            Step(2);
            Assert.That(follower.IsParked, Is.True);
            follower.UpdateMethod = UpdateMethod.LateUpdate;
            Assert.That(follower.IsParked, Is.False);
            SplineSystem.Step(UpdateMode.LateUpdate);
            var before = follower.Distance;
            Step();
            Assert.That(follower.Distance, Is.EqualTo(before));
            SplineSystem.Step(UpdateMode.LateUpdate);
            Assert.That(follower.Distance - before, Is.EqualTo(2.0 * Frame).Within(1e-5));
        }

        [Test]
        public void DisablingTheSplineWakesAndUnbatchesItsFollowers()
        {
            var spline = Straight();
            var follower = Parked(spline);
            spline.enabled = false;
            Assert.DoesNotThrow(() => Step(2));
            Assert.That(follower.IsBatched, Is.False);
            spline.enabled = true;
            Step(2);
            Assert.That(follower.IsBatched, Is.True);
            var before = follower.Distance;
            Step();
            Assert.That(follower.Distance - before, Is.EqualTo(2.0 * Frame).Within(1e-5));
            Object.DestroyImmediate(spline.gameObject);
            Assert.DoesNotThrow(() => Step(2));
            Assert.That(follower.IsBatched, Is.False);
        }

        [Test]
        public void FollowTargetWakesAParkedPositioner()
        {
            var spline = Straight();
            var leader = Parked(spline);
            var positioner = Create("Positioner").AddComponent<SplineAnchor>();
            positioner.Spline = spline;
            positioner.Position = 0.2;
            Step(2);
            Assert.That(positioner.IsParked, Is.True);
            positioner.FollowTarget = leader;
            positioner.FollowOffset = 1f;
            Step();
            Assert.That(positioner.IsBatched, Is.False);
            Assert.That(positioner.Distance, Is.EqualTo(leader.Distance + 1.0).Within(1e-4));
        }

        [Test]
        public void SpeedModifierWakesAParkedFollower()
        {
            var follower = Parked(Straight());
            follower.SpeedModifier.Keys = new[] { new SpeedKey(new ModifierRegion(0.0, 1.0), 2f, SpeedModifierMode.Multiply) };
            Step();
            var before = follower.Distance;
            Step();
            Assert.That(follower.Distance - before, Is.EqualTo(4.0 * Frame).Within(1e-5));
        }

        [Test]
        public void DirtySplineInAnotherPhaseIsFlushedBeforeTheBatch()
        {
            var spline = Straight();
            spline.UpdateMode = UpdateMode.LateUpdate;
            var positioner = Create("Positioner").AddComponent<SplineAnchor>();
            positioner.Spline = spline;
            positioner.Position = 1.0;
            Step(2);
            Assert.That(positioner.IsParked, Is.True);
            spline.SetPointPosition(4, new float3(20f, 3f, 0f));
            Step();
            AssertClose(new float3(20f, 3f, 0f), Position(positioner));
        }
    }
}
