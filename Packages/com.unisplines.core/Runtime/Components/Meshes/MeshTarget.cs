using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct MeshTarget
    {
        [NativeDisableUnsafePtrRestriction] public MeshVertex* Vertices;
        [NativeDisableUnsafePtrRestriction] public int* Indices;
        [NativeDisableUnsafePtrRestriction] public MeshResult* Result;
        public float4x4 WorldToLocal;
        public float3x3 NormalToLocal;
        public UVTransform Uv;
        public byte SkipTangents;

        public void Write(int index, float3 position, float3 normal, float3 alongU, float3 alongV, uint color, float2 uv)
        {
            Uv.Derivatives(alongU, alongV, out var tangent, out var bitangent);
            WriteRaw(index, position, normal, tangent, bitangent, color, Uv.Apply(uv));
        }

        public void WriteRaw(int index, float3 position, float3 normal, float3 tangent, float3 bitangent, uint color, float2 uv)
        {
            var localNormal = SplineMath.UnitOr(math.mul(NormalToLocal, normal), normal);
            var direction = new float3x3(WorldToLocal.c0.xyz, WorldToLocal.c1.xyz, WorldToLocal.c2.xyz);
            Vertices[index] = new MeshVertex
            {
                Position = math.transform(WorldToLocal, position),
                Normal = localNormal,
                Tangent = Tangent(localNormal, math.mul(direction, tangent), math.mul(direction, bitangent)),
                Color = color,
                Uv = uv
            };
        }

        public void WriteWithoutTangent(int index, float3 position, float3 normal, uint color, float2 uv)
        {
            Vertices[index] = new MeshVertex
            {
                Position = math.transform(WorldToLocal, position),
                Normal = LocalNormal(normal),
                Color = color,
                Uv = Uv.Apply(uv)
            };
        }

        public float3x3 Direction => new float3x3(WorldToLocal.c0.xyz, WorldToLocal.c1.xyz, WorldToLocal.c2.xyz);

        public float3 LocalPosition(float3 position)
        {
            return math.transform(WorldToLocal, position);
        }

        public float3 LocalDirection(float3 direction)
        {
            return math.mul(Direction, direction);
        }

        public float3 LocalNormal(float3 normal)
        {
            return SplineMath.UnitOr(math.mul(NormalToLocal, normal), normal);
        }

        public static float4 Tangent(float3 normal, float3 alongU, float3 alongV)
        {
            if (!SplineMath.TryNormalize(alongU - normal * math.dot(normal, alongU), math.max(SplineMath.DirectionEpsilonSq, 1e-8f * math.lengthsq(alongU)), out var tangent))
            {
                tangent = SplineMath.TryNormalize(math.cross(alongV, normal), out var fallback) ? fallback : SplineMath.PerpendicularUp(normal);
            }
            return new float4(tangent, math.dot(math.cross(normal, tangent), alongV) < 0f ? -1f : 1f);
        }

        public void Quad(int index, int a, int b, int c, int d)
        {
            var output = Indices + index;
            output[0] = a;
            output[1] = b;
            output[2] = c;
            output[3] = b;
            output[4] = d;
            output[5] = c;
        }

        public void Triangle(int index, int a, int b, int c)
        {
            var output = Indices + index;
            output[0] = a;
            output[1] = b;
            output[2] = c;
        }
    }
}
