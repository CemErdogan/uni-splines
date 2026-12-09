using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public struct MeshCheck
    {
        public bool Winding;
        public bool Tangents;
        public bool Handedness;
        public float MinArea;

        public static MeshCheck Surface => new MeshCheck { Winding = true, Tangents = true, Handedness = true, MinArea = 1e-9f };
    }

    public static class MeshTestUtility
    {
        public static ControlPoint[] Wave(int count, float spacing = 2f, float size = 1f)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                points[i] = new ControlPoint(new float3(i * spacing, math.sin(i * 0.7f) * 1.5f, math.cos(i * 0.3f)));
                points[i].Size = size * (1f + 0.3f * math.sin(i));
            }
            return points;
        }

        public static ControlPoint[] Uneven()
        {
            var x = new[] { 0f, 0.5f, 1f, 4f, 9f, 9.5f, 15f };
            var points = new ControlPoint[x.Length];
            for (var i = 0; i < x.Length; i++) points[i] = new ControlPoint(new float3(x[i], math.sin(x[i] * 0.3f), 0f));
            return points;
        }

        public static ControlPoint[] Corner()
        {
            return new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(6f, 0f, 0f)), new ControlPoint(new float3(6f, 0f, 6f)) };
        }

        public static Mesh SegmentedBox(int segments, float length, float half, bool caps, bool capSubMesh)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var sides = new List<int>();
            var ends = new List<int>();
            var corners = new[] { new float2(-half, -half), new float2(half, -half), new float2(half, half), new float2(-half, half) };
            for (var side = 0; side < 4; side++)
            {
                var a = corners[side];
                var b = corners[(side + 1) % 4];
                var edge = b - a;
                var normal = math.normalize(new float3(edge.y, -edge.x, 0f));
                var first = vertices.Count;
                for (var s = 0; s <= segments; s++)
                {
                    var z = length * s / segments;
                    vertices.Add(new Vector3(a.x, a.y, z));
                    vertices.Add(new Vector3(b.x, b.y, z));
                    normals.Add(normal);
                    normals.Add(normal);
                    uvs.Add(new Vector2(0f, z));
                    uvs.Add(new Vector2(1f, z));
                }
                for (var s = 0; s < segments; s++)
                {
                    var r = first + s * 2;
                    sides.AddRange(new[] { r, r + 1, r + 2, r + 1, r + 3, r + 2 });
                }
            }
            if (caps)
            {
                for (var end = 0; end < 2; end++)
                {
                    var z = end == 0 ? 0f : length;
                    var normal = new Vector3(0f, 0f, end == 0 ? -1f : 1f);
                    var first = vertices.Count;
                    for (var c = 0; c < 4; c++)
                    {
                        vertices.Add(new Vector3(corners[c].x, corners[c].y, z));
                        normals.Add(normal);
                        uvs.Add(new Vector2(corners[c].x, corners[c].y));
                    }
                    if (end == 0) ends.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
                    else ends.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            if (capSubMesh && caps)
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(sides, 0);
                mesh.SetTriangles(ends, 1);
            }
            else
            {
                sides.AddRange(ends);
                mesh.SetTriangles(sides, 0);
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Validate(Mesh mesh, int expectedTriangles, MeshCheck check)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var uvs = mesh.uv;
            var indices = AllIndices(mesh);
            Assert.That(indices.Length, Is.EqualTo(expectedTriangles * 3), "index count");
            Assert.That(mesh.vertexCount, Is.GreaterThan(0));
            if (vertices.Length > 65535) Assert.That(mesh.indexFormat, Is.EqualTo(UnityEngine.Rendering.IndexFormat.UInt32));
            var bounds = mesh.bounds;
            bounds.Expand(1e-3f);
            for (var i = 0; i < vertices.Length; i++)
            {
                if (!math.all(math.isfinite((float3)vertices[i]))) Assert.Fail($"vertex {i} not finite");
                if (!bounds.Contains(vertices[i])) Assert.Fail($"vertex {i} {vertices[i]} outside {mesh.bounds}");
                if (math.abs(normals[i].magnitude - 1f) > 1e-3f) Assert.Fail($"normal {i} {normals[i]} not unit");
                if (!check.Tangents) continue;
                var tangent = (float4)tangents[i];
                if (math.abs(math.length(tangent.xyz) - 1f) > 1e-3f) Assert.Fail($"tangent {i} {tangent} not unit");
                if (math.abs(math.dot(tangent.xyz, normals[i])) > 1e-3f) Assert.Fail($"tangent {i} not orthogonal to the normal");
                if (math.abs(tangent.w) != 1f) Assert.Fail($"tangent {i} handedness {tangent.w}");
            }
            for (var t = 0; t < indices.Length; t += 3)
            {
                var a = indices[t];
                var b = indices[t + 1];
                var c = indices[t + 2];
                if (a < 0 || a >= vertices.Length || b < 0 || b >= vertices.Length || c < 0 || c >= vertices.Length) Assert.Fail($"triangle {t / 3} out of range");
                float3 pa = vertices[a], pb = vertices[b], pc = vertices[c];
                var face = math.cross(pb - pa, pc - pa);
                if (math.length(face) <= check.MinArea) Assert.Fail($"triangle {t / 3} degenerate {pa} {pb} {pc}");
                if (check.Winding)
                {
                    var normal = (float3)normals[a] + (float3)normals[b] + (float3)normals[c];
                    if (math.dot(face, normal) <= 0f) Assert.Fail($"triangle {t / 3} winding against its normals");
                }
                if (check.Handedness) CheckHandedness(vertices, normals, tangents, uvs, a, b, c, t / 3);
            }
        }

        public static int[] AllIndices(Mesh mesh)
        {
            var all = new List<int>();
            for (var k = 0; k < mesh.subMeshCount; k++) all.AddRange(mesh.GetIndices(k));
            return all.ToArray();
        }

        static void CheckHandedness(Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector2[] uvs, int a, int b, int c, int triangle)
        {
            float3 e1 = vertices[b] - vertices[a];
            float3 e2 = vertices[c] - vertices[a];
            float2 d1 = uvs[b] - uvs[a];
            float2 d2 = uvs[c] - uvs[a];
            var determinant = d1.x * d2.y - d2.x * d1.y;
            if (math.abs(determinant) < 1e-6f) return;
            var tangent = (e1 * d2.y - e2 * d1.y) / determinant;
            var bitangent = (e2 * d1.x - e1 * d2.x) / determinant;
            var vertexTangent = (float4)tangents[a];
            float3 normal = normals[a];
            if (math.dot(math.normalize(tangent), vertexTangent.xyz) <= 0.5f) Assert.Fail($"triangle {triangle} tangent {vertexTangent} does not follow U {tangent}");
            if (math.dot(math.cross(normal, vertexTangent.xyz) * vertexTangent.w, bitangent) <= 0f) Assert.Fail($"triangle {triangle} handedness {vertexTangent.w} wrong");
        }

        public static void AssertWatertight(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var indices = mesh.GetIndices(0);
            var weld = new Dictionary<int3, int>();
            var ids = new int[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var key = (int3)math.round((float3)vertices[i] * 200f);
                if (!weld.TryGetValue(key, out var id))
                {
                    id = weld.Count;
                    weld.Add(key, id);
                }
                ids[i] = id;
            }
            var edges = new Dictionary<long, int>();
            for (var t = 0; t < indices.Length; t += 3)
            {
                for (var e = 0; e < 3; e++)
                {
                    var from = ids[indices[t + e]];
                    var to = ids[indices[t + (e + 1) % 3]];
                    var key = (long)math.min(from, to) << 32 | (uint)math.max(from, to);
                    edges.TryGetValue(key, out var count);
                    edges[key] = count + 1;
                }
            }
            foreach (var pair in edges) Assert.That(pair.Value, Is.EqualTo(2), "every welded edge is shared by two triangles");
        }
    }
}
