using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    unsafe struct ReferenceMeshWriter
    {
        public MeshTarget Target;
        [NativeDisableUnsafePtrRestriction] public float* SignMargins;

        public ReferenceMeshWriter(in MeshTarget target, float* signMargins)
        {
            Target = target;
            SignMargins = signMargins;
        }

        public void Write(int index, float3 position, float3 normal, float3 alongU, float3 alongV, uint color, float2 uv)
        {
            var inverse = math.select(1f / Target.Uv.Scale, 0f, math.abs(Target.Uv.Scale) < 1e-12f);
            var rotation = Target.Uv.Rotation;
            var tangent = alongU * (rotation.x * inverse.x) - alongV * (rotation.y * inverse.y);
            var bitangent = alongU * (rotation.y * inverse.x) + alongV * (rotation.x * inverse.y);
            var scaled = uv * Target.Uv.Scale;
            var applied = new float2(scaled.x * rotation.x - scaled.y * rotation.y, scaled.x * rotation.y + scaled.y * rotation.x) + Target.Uv.Offset;
            WriteRaw(index, position, normal, tangent, bitangent, color, applied);
        }

        public void WriteRaw(int index, float3 position, float3 normal, float3 tangent, float3 bitangent, uint color, float2 uv)
        {
            var localNormal = SplineMath.UnitOr(math.mul(Target.NormalToLocal, normal), normal);
            var direction = new float3x3(Target.WorldToLocal.c0.xyz, Target.WorldToLocal.c1.xyz, Target.WorldToLocal.c2.xyz);
            var localBitangent = math.mul(direction, bitangent);
            var localTangent = Tangent(localNormal, math.mul(direction, tangent), localBitangent);
            SignMargins[index] = math.abs(math.dot(math.cross(localNormal, localTangent.xyz), localBitangent)) * math.rsqrt(math.max(math.lengthsq(localBitangent), 1e-30f));
            Target.Vertices[index] = new MeshVertex
            {
                Position = math.transform(Target.WorldToLocal, position),
                Normal = localNormal,
                Tangent = localTangent,
                Color = color,
                Uv = uv
            };
        }

        static float4 Tangent(float3 normal, float3 alongU, float3 alongV)
        {
            if (!SplineMath.TryNormalize(alongU - normal * math.dot(normal, alongU), math.max(SplineMath.DirectionEpsilonSq, 1e-8f * math.lengthsq(alongU)), out var tangent))
            {
                tangent = SplineMath.TryNormalize(math.cross(alongV, normal), out var fallback) ? fallback : SplineMath.PerpendicularUp(normal);
            }
            return new float4(tangent, math.dot(math.cross(normal, tangent), alongV) < 0f ? -1f : 1f);
        }

        public void Quad(int index, int a, int b, int c, int d)
        {
            var output = Target.Indices + index;
            output[0] = a;
            output[1] = b;
            output[2] = c;
            output[3] = b;
            output[4] = d;
            output[5] = c;
        }

        public void Triangle(int index, int a, int b, int c)
        {
            var output = Target.Indices + index;
            output[0] = a;
            output[1] = b;
            output[2] = c;
        }
    }
}
