using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace UniSplines
{
    public sealed class SplineMoverBaker : Baker<SplineMover>
    {
        public override void Bake(SplineMover authoring)
        {
            var container = authoring.Spline;
            if (container != null)
            {
                DependsOn(container);
                DependsOn(container.transform);
            }
            var batchable = IsBatchable(authoring);
            var entity = GetEntity(batchable ? TransformUsageFlags.Dynamic | TransformUsageFlags.WorldSpace : TransformUsageFlags.Dynamic);
            if (!batchable) return;
            var follow = new SplineFollow
            {
                Spline = container == null ? Entity.Null : GetEntity(container, TransformUsageFlags.None),
                Speed = authoring.Follow && authoring.FollowMode != FollowMode.Time ? authoring.Speed : 0f,
                Duration = authoring.Follow && authoring.FollowMode == FollowMode.Time ? authoring.Duration : 0f,
                Wrap = authoring.Wrap,
                Direction = authoring.Direction == Direction.Backward ? -1 : 1,
                ClipFrom = authoring.ClipFrom,
                ClipTo = authoring.ClipTo,
                Offset = authoring.Motion.Offset
            };
            if (container != null) ResolveStart(authoring, container, ref follow);
            AddComponent(entity, follow);
        }

        public static bool IsBatchable(SplineMover follower)
        {
            var motion = follower.Motion;
            return follower.PhysicsMode == PhysicsMode.Transform
                && follower.ApplyDirectionRotation
                && math.all(motion.ApplyPosition)
                && math.all(motion.ApplyRotation)
                && !math.any(motion.ApplyScale)
                && math.all(motion.RotationOffset == float3.zero)
                && !motion.Is2D
                && !motion.RetainLocalPosition
                && !motion.RetainLocalRotation
                && follower.SpeedModifier.Keys.Length == 0
                && follower.OffsetModifier.Keys.Length == 0
                && follower.RotationModifier.Keys.Length == 0;
        }

        static void ResolveStart(SplineMover authoring, SplineContainer container, ref SplineFollow follow)
        {
            if (container.isActiveAndEnabled)
            {
                Resolve(authoring, container.Native, ref follow);
                return;
            }
            var blob = SplineBlob.Create(container, Allocator.Temp);
            var spline = blob.Value.CreateSpline(container.transform.localToWorldMatrix, Allocator.Temp);
            Resolve(authoring, spline, ref follow);
            spline.Dispose();
            blob.Dispose();
        }

        static void Resolve(SplineMover authoring, in NativeSpline spline, ref SplineFollow follow)
        {
            follow.Distance = FollowStep.DistanceAtClipPercent(spline, follow, authoring.StartPosition, out var clipLength);
            follow.ClipLength = clipLength;
        }
    }
}
