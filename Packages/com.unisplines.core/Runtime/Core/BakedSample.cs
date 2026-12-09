using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace UniSplines
{
    [StructLayout(LayoutKind.Sequential)]
    public struct BakedSample
    {
        public float4 PositionSize;
        public float4 ForwardDistance;

        public float3 Position => PositionSize.xyz;

        public float Size => PositionSize.w;

        public float3 Forward => ForwardDistance.xyz;

        public float Distance => ForwardDistance.w;
    }
}
