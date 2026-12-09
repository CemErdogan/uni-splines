using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract partial class SplineTracker
    {
        Transform _cachedTransform;
        Transform _bodyOwner;
        Rigidbody _body;
        Rigidbody2D _body2D;

        internal Transform CachedTransform => ReferenceEquals(_cachedTransform, null) ? _cachedTransform = transform : _cachedTransform;

        void ForgetBody()
        {
            _bodyResolved = false;
            _bodyOwner = null;
            _body = null;
            _body2D = null;
        }

        void ResolveBody(Transform target)
        {
            if (_bodyResolved && ReferenceEquals(_bodyOwner, target)) return;
            _bodyResolved = true;
            _bodyOwner = target;
            _body = null;
            _body2D = null;
            if (_physicsMode == PhysicsMode.Rigidbody) target.TryGetComponent(out _body);
            else if (_physicsMode == PhysicsMode.Rigidbody2D) target.TryGetComponent(out _body2D);
        }

        TracerPose ReadPose(Transform target, in MotionData motion)
        {
            var pose = new TracerPose { Rotation = quaternion.identity, Scale = new float3(1f) };
            var readsPosition = motion.ReadsPosition;
            var readsRotation = motion.ReadsRotation;
            if (readsPosition || readsRotation)
            {
                if (_physicsMode != PhysicsMode.Transform) ResolveBody(target);
                if (_physicsMode == PhysicsMode.Rigidbody && _body != null)
                {
                    pose.Position = _body.position;
                    pose.Rotation = _body.rotation;
                }
                else if (_physicsMode == PhysicsMode.Rigidbody2D && _body2D != null)
                {
                    var position = _body2D.position;
                    pose.Position = new float3(position.x, position.y, target.position.z);
                    pose.Rotation = quaternion.RotateZ(math.radians(_body2D.rotation));
                }
                else
                {
                    target.GetPositionAndRotation(out var position, out var rotation);
                    pose.Position = position;
                    pose.Rotation = rotation;
                }
            }
            if (motion.WritesScale && !math.all(motion.ApplyScale)) pose.Scale = target.localScale;
            return pose;
        }

        void WritePose(Transform target, in TracerPose pose, bool writesScale)
        {
            if (_physicsMode != PhysicsMode.Transform) ResolveBody(target);
            if (_physicsMode == PhysicsMode.Rigidbody && _body != null)
            {
                _body.MovePosition(pose.Position);
                _body.MoveRotation(pose.Rotation);
                if (!_body.isKinematic) _body.linearVelocity = AlignVelocity(_body.linearVelocity, TravelDirection());
            }
            else if (_physicsMode == PhysicsMode.Rigidbody2D && _body2D != null)
            {
                _body2D.MovePosition(pose.Position.xy);
                var right = math.mul(pose.Rotation, new float3(1f, 0f, 0f));
                _body2D.MoveRotation(math.degrees(math.atan2(right.y, right.x)));
                if (_body2D.bodyType == RigidbodyType2D.Dynamic)
                {
                    var direction = TravelDirection();
                    var velocity = _body2D.linearVelocity;
                    var planar = math.normalizesafe(direction.xy);
                    _body2D.linearVelocity = AlignVelocity(new float3(velocity.x, velocity.y, 0f), new float3(planar, 0f)).xy;
                }
            }
            else
            {
                target.SetPositionAndRotation(pose.Position, pose.Rotation);
            }
            if (writesScale) target.localScale = pose.Scale;
        }

        float3 TravelDirection()
        {
            var direction = math.normalizesafe(_travelForward);
            return State.Direction < 0 ? -direction : direction;
        }

        float3 AlignVelocity(float3 velocity, float3 direction)
        {
            switch ((_motion ?? DefaultMotion).VelocityMode)
            {
                case VelocityMode.Zero:
                    return float3.zero;
                case VelocityMode.Align:
                    return direction * math.length(velocity);
                case VelocityMode.AlignRealistic:
                    return direction * math.dot(velocity, direction);
                default:
                    return velocity;
            }
        }
    }
}
