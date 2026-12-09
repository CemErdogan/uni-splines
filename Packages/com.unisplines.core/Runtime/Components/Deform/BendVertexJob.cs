using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct BendVertexJob : IJobParallelFor
    {
        public BendCurve Curve;
        [NativeDisableUnsafePtrRestriction] public BendTargetData* Targets;
        public int TargetCount;
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float3> Normals;
        [ReadOnly] public NativeArray<float4> Tangents;
        [WriteOnly] public NativeArray<float3> BentPositions;
        [WriteOnly] public NativeArray<float3> BentNormals;
        [WriteOnly] public NativeArray<float4> BentTangents;

        public void Execute(int index)
        {
            var target = BendKernel.FindTarget(Targets, TargetCount, index);
            BendKernel.DeformVertex(Curve, Targets[target], Positions[index], Normals[index], Tangents[index], out var position, out var normal, out var tangent);
            BentPositions[index] = position;
            BentNormals[index] = normal;
            BentTangents[index] = tangent;
        }
    }
}
