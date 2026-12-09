using Unity.Burst;
using Unity.Collections;
using UnityEngine.Jobs;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    struct PoseWriteJob : IJobParallelForTransform
    {
        [ReadOnly] public NativeArray<PlacementPose> Poses;

        public void Execute(int index, TransformAccess transform)
        {
            if (index >= Poses.Length) return;
            var pose = Poses[index];
            transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            transform.localScale = pose.Scale;
        }
    }
}
