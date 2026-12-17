using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    public static unsafe partial class SplineOps
    {
        public static void SlicePolyline(ReadOnlySpan<float3> polyline, float from, float to, NativeList<float3> output)
        {
            fixed (float3* input = polyline)
            {
                PolylineFitter.Slice(input, polyline.Length, from, to, output.GetUnsafeList());
            }
        }
    }
}
