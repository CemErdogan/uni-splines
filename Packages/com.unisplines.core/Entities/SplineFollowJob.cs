using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    public partial struct SplineFollowJob : IJobEntity
    {
        [ReadOnly] public ComponentLookup<SplineRef> Splines;
        public float DeltaTime;

        void Execute(ref SplineFollow follow, ref LocalTransform transform)
        {
            if (!Splines.TryGetComponent(follow.Spline, out var spline) || !spline.Spline.IsCreated) return;
            FollowStep.Step(spline.Spline, ref follow, DeltaTime, ref transform.Position, ref transform.Rotation);
        }
    }
}
