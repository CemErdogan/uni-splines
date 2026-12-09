using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SourceMeshBuilder
    {
        [BurstCompile]
        public static void Interleave([NoAlias] float3* positions, [NoAlias] float3* normals, [NoAlias] float4* tangents, [NoAlias] float2* uvs, [NoAlias] float4* colors, int count, in float4x4 matrix, [NoAlias] SourceVertex* output, out float zMin, out float zMax)
        {
            var linear = new float3x3(matrix.c0.xyz, matrix.c1.xyz, matrix.c2.xyz);
            var cofactor = new float3x3(math.cross(linear.c1, linear.c2), math.cross(linear.c2, linear.c0), math.cross(linear.c0, linear.c1));
            var mirrored = math.dot(linear.c0, cofactor.c0) < 0f;
            var normalSign = mirrored ? -1f : 1f;
            zMin = float.MaxValue;
            zMax = float.MinValue;
            for (var i = 0; i < count; i++)
            {
                var position = math.transform(matrix, positions[i]);
                var normal = normals != null ? normals[i] : new float3(0f, 1f, 0f);
                normal = SplineMath.UnitOr(math.mul(cofactor, normal) * normalSign, new float3(0f, 1f, 0f));
                var tangent = tangents != null ? tangents[i] : new float4(SplineMath.PerpendicularUp(normal), 1f);
                var direction = SplineMath.UnitOr(math.mul(linear, tangent.xyz), SplineMath.PerpendicularUp(normal));
                output[i] = new SourceVertex
                {
                    Position = position,
                    Normal = normal,
                    Tangent = new float4(direction, (tangent.w < 0f ? -1f : 1f) * normalSign),
                    Color = colors != null ? colors[i] : new float4(1f),
                    Uv = uvs != null ? uvs[i] : float2.zero
                };
                zMin = math.min(zMin, position.z);
                zMax = math.max(zMax, position.z);
            }
            if (count == 0)
            {
                zMin = 0f;
                zMax = 0f;
            }
        }

        [BurstCompile]
        public static void AppendTriangles([NoAlias] int* indices, int count, [NoAlias] SourceVertex* vertices, int vertexCount, float zMin, float zMax, float margin, int kind, int classify, int flip, [NoAlias] int* output, out int written)
        {
            written = 0;
            for (var t = 0; t + 2 < count; t += 3)
            {
                var a = indices[t];
                var b = indices[t + 1];
                var c = indices[t + 2];
                if ((uint)a >= (uint)vertexCount || (uint)b >= (uint)vertexCount || (uint)c >= (uint)vertexCount) continue;
                var triangleKind = SourceMeshPart.Body;
                if (classify != 0)
                {
                    var high = math.max(vertices[a].Position.z, math.max(vertices[b].Position.z, vertices[c].Position.z));
                    var low = math.min(vertices[a].Position.z, math.min(vertices[b].Position.z, vertices[c].Position.z));
                    if (high <= zMin + margin) triangleKind = SourceMeshPart.StartCap;
                    else if (low >= zMax - margin) triangleKind = SourceMeshPart.EndCap;
                }
                if (triangleKind != kind) continue;
                output[written] = a;
                output[written + 1] = flip != 0 ? c : b;
                output[written + 2] = flip != 0 ? b : c;
                written += 3;
            }
        }
    }
}
