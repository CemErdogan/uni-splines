using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine.Jobs;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    struct TransformReadJob : IJobParallelForTransform
    {
        [WriteOnly] public NativeArray<float4x4> Matrices;

        public void Execute(int index, TransformAccess transform)
        {
            Matrices[index] = transform.localToWorldMatrix;
        }
    }
}
