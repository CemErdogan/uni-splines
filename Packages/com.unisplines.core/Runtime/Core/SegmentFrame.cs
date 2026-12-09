using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace UniSplines
{
    [StructLayout(LayoutKind.Sequential)]
    struct SegmentFrame
    {
        public float3 StartUp;
        public float Twist;
        public float3 StartForward;
        public int Steps;
    }
}
