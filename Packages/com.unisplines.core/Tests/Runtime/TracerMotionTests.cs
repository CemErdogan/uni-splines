using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class TracerMotionTests : TracerTestBase
    {
        SplineContainer Curve()
        {
            return CreateSpline(Uneven());
        }

        SplineMover Still(SplineContainer spline, double percent, bool batched)
        {
            var follower = CreateFollower(spline, 0f);
            follower.ForceComponentPath = !batched;
            follower.StartPosition = percent;
            return follower;
        }

        static float Angle(quaternion a, quaternion b)
        {
            return math.degrees(2f * math.acos(math.min(math.abs(math.dot(a.value, b.value)), 1f)));
        }

        [Test]
        public void PositionAndRotationFollowTheSample([Values] bool batched)
        {
            var spline = Curve();
            var follower = Still(spline, 0.35, batched);
            Step();
            var sample = follower.Result;
            AssertClose(sample.Position, Position(follower));
            Assert.That(Angle(quaternion.LookRotationSafe(sample.Forward, sample.Up), follower.transform.rotation), Is.LessThan(0.05f));
            Assert.That(follower.ModifiedResult.Position, Is.EqualTo(sample.Position));
        }

        [Test]
        public void AxisTogglesKeepTheObjectsOwnValues([Values] bool batched)
        {
            var spline = Curve();
            var follower = Still(spline, 0.5, batched);
            follower.transform.SetPositionAndRotation(new Vector3(100f, 200f, 300f), Quaternion.Euler(10f, 20f, 30f));
            follower.transform.localScale = new Vector3(4f, 5f, 6f);
            follower.Motion.ApplyPosition = new bool3(true, false, true);
            follower.Motion.ApplyRotation = new bool3(false, true, false);
            follower.Motion.ApplyScale = new bool3(true, false, false);
            follower.Motion.BaseScale = new float3(2f, 3f, 4f);
            Step();
            var sample = follower.Result;
            var position = Position(follower);
            Assert.That(position.x, Is.EqualTo(sample.Position.x).Within(1e-4f));
            Assert.That(position.y, Is.EqualTo(200f).Within(1e-4f));
            Assert.That(position.z, Is.EqualTo(sample.Position.z).Within(1e-4f));
            var target = math.EulerZXY(quaternion.LookRotationSafe(sample.Forward, sample.Up));
            var euler = math.EulerZXY(follower.transform.rotation);
            Assert.That(math.degrees(euler.x), Is.EqualTo(10f).Within(0.05f));
            Assert.That(euler.y, Is.EqualTo(target.y).Within(1e-3f));
            Assert.That(math.degrees(euler.z), Is.EqualTo(30f).Within(0.05f));
            var scale = (float3)follower.transform.localScale;
            Assert.That(scale.x, Is.EqualTo(2f * sample.Size).Within(1e-5f));
            Assert.That(scale.y, Is.EqualTo(5f).Within(1e-5f));
            Assert.That(scale.z, Is.EqualTo(6f).Within(1e-5f));
        }

        [Test]
        public void OffsetsAndScaleBySize([Values] bool batched)
        {
            var points = Uneven();
            for (var i = 0; i < points.Length; i++) points[i].Size = 1f + i * 0.25f;
            var spline = CreateSpline(points);
            var follower = Still(spline, 0.42, batched);
            follower.Motion.Offset = new float2(1.5f, -0.5f);
            follower.Motion.RotationOffset = new float3(0f, 90f, 0f);
            follower.Motion.ApplyScale = new bool3(true);
            follower.Motion.BaseScale = new float3(1f, 2f, 3f);
            Step();
            var sample = follower.Result;
            AssertClose(sample.Position + sample.Right * 1.5f - sample.Up * 0.5f, Position(follower));
            var expected = math.mul(quaternion.LookRotationSafe(sample.Forward, sample.Up), quaternion.EulerZXY(0f, math.radians(90f), 0f));
            Assert.That(Angle(expected, follower.transform.rotation), Is.LessThan(0.05f));
            AssertClose(new float3(1f, 2f, 3f) * sample.Size, follower.transform.localScale, 1e-4f);
            Assert.That(sample.Size, Is.GreaterThan(1.5f));
        }

        [Test]
        public void TwoDimensionalModeRotatesAroundZ([Values] bool batched)
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(3f, 3f, 0f)), new ControlPoint(new float3(6f, 3f, 0f)) };
            var spline = CreateSpline(points, false, SplineType.Linear);
            var follower = Still(spline, 0.2, batched);
            follower.Motion.Is2D = true;
            Step();
            var right = math.mul(follower.transform.rotation, new float3(1f, 0f, 0f));
            AssertClose(math.normalize(new float3(1f, 1f, 0f)), right, 1e-4f);
            var forward = math.mul(follower.transform.rotation, new float3(0f, 0f, 1f));
            AssertClose(new float3(0f, 0f, 1f), forward, 1e-4f);
        }

        [Test]
        public void FacesTravelDirectionWhenMovingBackward([Values] bool batched, [Values] bool face)
        {
            var spline = Curve();
            var follower = Still(spline, 0.5, batched);
            follower.Direction = Direction.Backward;
            follower.ApplyDirectionRotation = face;
            Step();
            var sample = follower.Result;
            var forward = math.mul(follower.transform.rotation, new float3(0f, 0f, 1f));
            AssertClose(face ? -sample.Forward : sample.Forward, forward, 1e-4f);
        }

        [Test]
        public void RetainKeepsTheOffsetRelativeToTheSplineFrame([Values] bool batched)
        {
            var spline = CreateSpline(Ring(8, 6f), true);
            var follower = CreateFollower(spline, 5f, FollowWrap.Loop);
            follower.ForceComponentPath = !batched;
            follower.Motion.RetainLocalPosition = true;
            follower.Motion.RetainLocalRotation = true;
            follower.Follow = false;
            Step();
            var sample = follower.Result;
            var frame = quaternion.LookRotationSafe(sample.Forward, sample.Up);
            var local = new float3(0.5f, 1f, 0f);
            var twist = quaternion.EulerZXY(0f, 0f, 0.4f);
            follower.transform.SetPositionAndRotation(sample.Position + math.mul(frame, local), math.mul(frame, twist));
            Step();
            follower.Follow = true;
            Step(20);
            sample = follower.Result;
            frame = quaternion.LookRotationSafe(sample.Forward, sample.Up);
            AssertClose(sample.Position + math.mul(frame, local), Position(follower), 1e-3f);
            Assert.That(Angle(math.mul(frame, twist), follower.transform.rotation), Is.LessThan(0.1f));
        }

        Rigidbody Body(SplineMover follower)
        {
            var body = follower.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            follower.PhysicsMode = PhysicsMode.Rigidbody;
            return body;
        }

        [Test]
        public void RigidbodyMovesThroughThePhysicsStep()
        {
            var spline = Curve();
            var follower = Still(spline, 0.3, false);
            var body = Body(follower);
            body.isKinematic = true;
            Step();
            Assert.That(follower.IsBatched, Is.False);
            Physics.Simulate(Frame);
            AssertClose(follower.Result.Position, body.position, 1e-3f);
        }

        [Test]
        public void RigidbodyVelocityModes([Values] VelocityMode mode)
        {
            var spline = Curve();
            var follower = Still(spline, 0.3, false);
            var body = Body(follower);
            follower.Motion.VelocityMode = mode;
            Step();
            var initial = new float3(3f, 4f, 0f);
            body.linearVelocity = initial;
            follower.SetPercent(0.31);
            var direction = math.normalize(follower.Result.Forward);
            var velocity = (float3)body.linearVelocity;
            switch (mode)
            {
                case VelocityMode.Zero:
                    AssertClose(float3.zero, velocity);
                    break;
                case VelocityMode.Preserve:
                    AssertClose(initial, velocity);
                    break;
                case VelocityMode.Align:
                    AssertClose(direction * 5f, velocity, 1e-3f);
                    break;
                default:
                    AssertClose(direction * math.dot(initial, direction), velocity, 1e-3f);
                    break;
            }
        }

        [Test]
        public void Rigidbody2DMovesAndAlignsVelocity([Values] VelocityMode mode)
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(4f, 4f, 0f)), new ControlPoint(new float3(8f, 4f, 0f)) };
            var spline = CreateSpline(points, false, SplineType.Linear);
            var follower = Still(spline, 0.25, false);
            var body = follower.gameObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            follower.PhysicsMode = PhysicsMode.Rigidbody2D;
            follower.Motion.Is2D = true;
            follower.Motion.VelocityMode = mode;
            Step();
            body.linearVelocity = new Vector2(0f, 2f);
            follower.SetPercent(0.26);
            var direction = math.normalize(new float2(1f, 1f));
            var velocity = (float2)body.linearVelocity;
            var expected = mode == VelocityMode.Zero ? float2.zero : mode == VelocityMode.Preserve ? new float2(0f, 2f) : mode == VelocityMode.Align ? direction * 2f : direction * math.dot(new float2(0f, 2f), direction);
            Assert.That(math.distance(expected, velocity), Is.LessThan(1e-3f), $"{expected} {velocity}");
            Physics2D.Simulate(Frame);
            var position = body.position;
            Assert.That(math.distance(follower.Result.Position.xy, new float2(position.x, position.y)), Is.LessThan(0.1f));
            Assert.That(body.rotation, Is.EqualTo(45f).Within(0.5f));
        }

        [Test]
        public void MotionAppliedFiresAfterTheWrite([Values] bool batched)
        {
            var spline = Curve();
            var follower = CreateFollower(spline, 4f);
            follower.ForceComponentPath = !batched;
            var calls = 0;
            var matched = 0;
            follower.OnMotionApplied += tracer =>
            {
                calls++;
                if (math.distance(tracer.Result.Position, Position(tracer)) < 1e-4f) matched++;
            };
            Step(5);
            Assert.That(calls, Is.GreaterThanOrEqualTo(5));
            Assert.That(matched, Is.EqualTo(calls));
        }
    }
}
