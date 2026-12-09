using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    [BurstCompile]
    public struct PlaceInstancesJob : IJobParallelFor
    {
        public NativeSpline Spline;
        public double Phase;
        public float Scale;
        [WriteOnly] public NativeArray<Matrix4x4> Matrices;

        public void Execute(int index)
        {
            var percent = math.frac((double)index / Matrices.Length + Phase);
            var sample = Spline.Evaluate(percent);
            Matrices[index] = float4x4.TRS(sample.Position, sample.Rotation, new float3(sample.Size * Scale));
        }
    }
}
