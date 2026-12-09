using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace UniSplines
{
    [StructLayout(LayoutKind.Sequential)]
    public struct CubicSegment
    {
        public float4 C0;
        public float4 C1;
        public float4 C2;
        public float4 C3;
    }
}
