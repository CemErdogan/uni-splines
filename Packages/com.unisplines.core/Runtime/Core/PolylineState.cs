using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    struct PolylineState
    {
        public UnsafeList<float3> Input;
        public UnsafeList<ControlPoint> Applied;
        public PolylineFit Fit;
        public float4x4 Matrix;
        public float3 StartNormal;
        public int Conversion;
        public int Seeded;

        public bool IsCreated => Input.IsCreated;

        public static PolylineState Create()
        {
            return new PolylineState
            {
                Input = new UnsafeList<float3>(0, Allocator.Persistent),
                Applied = new UnsafeList<ControlPoint>(0, Allocator.Persistent)
            };
        }

        public void Dispose()
        {
            if (Input.IsCreated) Input.Dispose();
            if (Applied.IsCreated) Applied.Dispose();
            this = default;
        }
    }
}
