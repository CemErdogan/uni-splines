using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace UniSplines
{
    [StructLayout(LayoutKind.Sequential)]
    struct SegmentAttributes
    {
        public float3 StartNormal;
        public float StartSize;
        public float3 EndNormal;
        public float EndSize;
        public float4 StartColor;
        public float4 EndColor;
    }
}
