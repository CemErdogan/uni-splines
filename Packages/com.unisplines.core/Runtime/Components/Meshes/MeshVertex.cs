using Unity.Mathematics;

namespace UniSplines
{
    struct MeshVertex
    {
        public float3 Position;
        public float3 Normal;
        public float4 Tangent;
        public uint Color;
        public float2 Uv;

        public static uint PackColor(float4 color)
        {
            var bytes = (uint4)math.round(math.saturate(color) * 255f);
            return bytes.x | (bytes.y << 8) | (bytes.z << 16) | (bytes.w << 24);
        }
    }
}
