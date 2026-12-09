using Unity.Mathematics;

namespace UniSplines
{
    struct SweepRing
    {
        public float3 Position;
        public float3 Forward;
        public float3 Up;
        public float3 Right;
        public float3 Miter;
        public float3 Scale;
        public float4 Color;
        public float MiterLimit;
        public float Radius;
        public float U;
        public float SpeedU;
        public float Percent;
        public int Strip;
    }
}
