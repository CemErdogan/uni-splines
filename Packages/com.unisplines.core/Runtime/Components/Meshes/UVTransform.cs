using Unity.Mathematics;

namespace UniSplines
{
    struct UVTransform
    {
        public float2 Scale;
        public float2 Offset;
        public float2 Rotation;

        public UVTransform(float2 scale, float2 offset, float degrees)
        {
            Scale = scale;
            Offset = offset;
            math.sincos(math.radians(degrees), out var sin, out var cos);
            Rotation = new float2(cos, sin);
        }

        public float2 Apply(float2 uv)
        {
            var scaled = uv * Scale;
            return new float2(scaled.x * Rotation.x - scaled.y * Rotation.y, scaled.x * Rotation.y + scaled.y * Rotation.x) + Offset;
        }

        public void Derivatives(float3 alongU, float3 alongV, out float3 tangent, out float3 bitangent)
        {
            var inverse = math.select(1f / Scale, 0f, math.abs(Scale) < 1e-12f);
            tangent = alongU * (Rotation.x * inverse.x) - alongV * (Rotation.y * inverse.y);
            bitangent = alongU * (Rotation.y * inverse.x) + alongV * (Rotation.x * inverse.y);
        }
    }
}
