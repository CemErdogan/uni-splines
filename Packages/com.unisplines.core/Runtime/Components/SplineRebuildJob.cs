using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    struct SplineRebuildJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<NativeSpline> Splines;
        [WriteOnly] public NativeArray<bool> Changed;

        public void Execute(int index)
        {
            var spline = Splines[index];
            Changed[index] = spline.Rebuild();
        }
    }
}
