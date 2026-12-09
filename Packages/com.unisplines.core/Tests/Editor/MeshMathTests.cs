using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class MeshMathTests
    {
        [Test]
        public void UVTransformScalesRotatesThenOffsets()
        {
            var transform = new UVTransform(new float2(2f, 3f), new float2(0.5f, -1f), 90f);
            var result = transform.Apply(new float2(1f, 1f));
            Assert.That(math.distance(result, new float2(-3f + 0.5f, 2f - 1f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void UVTransformDerivativesInvertTheMapping([Values(0f, 30f, 135f)] float degrees)
        {
            var transform = new UVTransform(new float2(2f, 0.5f), new float2(0.3f, 0.1f), degrees);
            var alongU = new float3(3f, 0f, 1f);
            var alongV = new float3(0f, 2f, 0.5f);
            transform.Derivatives(alongU, alongV, out var tangent, out var bitangent);
            var origin = transform.Apply(float2.zero);
            var columnU = transform.Apply(new float2(1f, 0f)) - origin;
            var columnV = transform.Apply(new float2(0f, 1f)) - origin;
            var jacobian = new float2x2(columnU, columnV);
            var inverse = math.inverse(jacobian);
            var expectedTangent = alongU * inverse.c0.x + alongV * inverse.c0.y;
            var expectedBitangent = alongU * inverse.c1.x + alongV * inverse.c1.y;
            Assert.That(math.distance(tangent, expectedTangent), Is.LessThan(1e-4f));
            Assert.That(math.distance(bitangent, expectedBitangent), Is.LessThan(1e-4f));
        }

        [Test]
        public void TangentHandednessFollowsTheBitangent()
        {
            var normal = new float3(0f, 1f, 0f);
            var positive = MeshTarget.Tangent(normal, new float3(1f, 0.2f, 0f), new float3(0f, 0f, -1f));
            Assert.That(math.distance(positive.xyz, new float3(1f, 0f, 0f)), Is.LessThan(1e-5f));
            Assert.That(math.dot(math.cross(normal, positive.xyz) * positive.w, new float3(0f, 0f, -1f)), Is.GreaterThan(0f));
            var negative = MeshTarget.Tangent(normal, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            Assert.That(negative.w, Is.EqualTo(-1f));
            var degenerate = MeshTarget.Tangent(normal, float3.zero, new float3(0f, 0f, 1f));
            Assert.That(math.length(degenerate.xyz), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(math.abs(math.dot(degenerate.xyz, normal)), Is.LessThan(1e-5f));
        }

        [Test]
        public void ColorsPackAsFourBytes()
        {
            var packed = MeshVertex.PackColor(new float4(1f, 0.5f, 0f, 0.25f));
            Assert.That(packed & 0xFF, Is.EqualTo(255));
            Assert.That((packed >> 8) & 0xFF, Is.EqualTo(128));
            Assert.That((packed >> 16) & 0xFF, Is.EqualTo(0));
            Assert.That(packed >> 24, Is.EqualTo(64));
            Assert.That(math.distance(UnpackColor(packed), new float4(1f, 0.5f, 0f, 0.25f)), Is.LessThan(0.01f));
            Assert.That(MeshVertex.PackColor(new float4(2f, -1f, 0f, 1f)), Is.EqualTo(0xFF0000FFu));
            Assert.That(UnsafeUtility.SizeOf<MeshVertex>(), Is.EqualTo(52));
        }

        static float4 UnpackColor(uint color)
        {
            return new float4(color & 0xFF, (color >> 8) & 0xFF, (color >> 16) & 0xFF, color >> 24) * (1f / 255f);
        }

        static MeshResult Finish(MeshVertex[] source, int[] sourceIndices, bool recalculate, bool flip, bool doubleSided, bool inflate, out MeshVertex[] vertices, out int[] indices)
        {
            using var vertexBuffer = new NativeArray<MeshVertex>(source.Length * 2, Allocator.Temp);
            using var indexBuffer = new NativeArray<int>(sourceIndices.Length * 2, Allocator.Temp);
            using var result = new NativeArray<MeshResult>(1, Allocator.Temp);
            NativeArray<MeshVertex>.Copy(source, vertexBuffer, source.Length);
            NativeArray<int>.Copy(sourceIndices, indexBuffer, sourceIndices.Length);
            new MeshFinishJob
            {
                Vertices = (MeshVertex*)vertexBuffer.GetUnsafePtr(),
                Indices = (int*)indexBuffer.GetUnsafePtr(),
                Result = (MeshResult*)result.GetUnsafePtr(),
                VertexCount = source.Length,
                IndexCount = sourceIndices.Length,
                RecalculateNormals = recalculate,
                CalculateTangents = true,
                FlipFaces = flip,
                DoubleSided = doubleSided,
                InflateByTangentW = inflate
            }.Run();
            var output = result[0];
            vertices = vertexBuffer.GetSubArray(0, output.VertexCount).ToArray();
            indices = new int[output.IndexCount];
            if (output.Uses16BitIndices != 0)
            {
                var packed = indexBuffer.Reinterpret<ushort>(sizeof(int));
                for (var i = 0; i < indices.Length; i++) indices[i] = packed[i];
            }
            else
            {
                for (var i = 0; i < indices.Length; i++) indices[i] = indexBuffer[i];
            }
            return output;
        }

        static MeshVertex[] Quad()
        {
            var vertices = new MeshVertex[4];
            for (var i = 0; i < 4; i++)
            {
                vertices[i] = new MeshVertex
                {
                    Position = new float3(i & 1, 0f, i >> 1),
                    Normal = new float3(0f, 1f, 0f),
                    Tangent = new float4(1f, 0f, 0f, 1f)
                };
            }
            return vertices;
        }

        [Test]
        public void FinishPacksIndicesAndComputesBounds()
        {
            var result = Finish(Quad(), new[] { 0, 2, 1, 1, 2, 3 }, false, false, false, false, out var vertices, out var indices);
            Assert.That(result.Uses16BitIndices, Is.EqualTo(1));
            Assert.That(indices, Is.EqualTo(new[] { 0, 2, 1, 1, 2, 3 }));
            Assert.That(math.all(result.Min == float3.zero), Is.True);
            Assert.That(math.all(result.Max == new float3(1f, 0f, 1f)), Is.True);
            Assert.That(vertices.Length, Is.EqualTo(4));
        }

        [Test]
        public void FinishRecalculatesNormalsFromTriangles()
        {
            var quad = Quad();
            for (var i = 0; i < quad.Length; i++) quad[i].Normal = new float3(1f, 0f, 0f);
            Finish(quad, new[] { 0, 2, 1, 1, 2, 3 }, true, false, false, false, out var vertices, out _);
            for (var i = 0; i < vertices.Length; i++) Assert.That(math.distance(vertices[i].Normal, new float3(0f, 1f, 0f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void FinishFlipsAndDuplicates()
        {
            Finish(Quad(), new[] { 0, 2, 1, 1, 2, 3 }, false, true, false, false, out var flipped, out var flippedIndices);
            Assert.That(flippedIndices, Is.EqualTo(new[] { 0, 1, 2, 1, 3, 2 }));
            Assert.That(flipped[0].Normal.y, Is.EqualTo(-1f));
            Assert.That(flipped[0].Tangent.w, Is.EqualTo(-1f));
            var result = Finish(Quad(), new[] { 0, 2, 1, 1, 2, 3 }, false, false, true, false, out var doubled, out var doubledIndices);
            Assert.That(result.VertexCount, Is.EqualTo(8));
            Assert.That(doubledIndices, Is.EqualTo(new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6 }));
            Assert.That(doubled[5].Normal.y, Is.EqualTo(-1f));
            Assert.That(doubled[1].Normal.y, Is.EqualTo(1f));
        }

        [Test]
        public void FinishInflatesBoundsByTheLineWidth()
        {
            var quad = Quad();
            for (var i = 0; i < quad.Length; i++) quad[i].Tangent.w = 0f;
            quad[2].Tangent.w = -0.75f;
            var result = Finish(quad, new[] { 0, 2, 1 }, false, false, false, true, out _, out _);
            Assert.That(math.all(result.Min == new float3(-0.75f)), Is.True);
            Assert.That(math.all(result.Max == new float3(1.75f, 0.75f, 1.75f)), Is.True);
        }

        static CurveSample[] Samples(float3[] positions)
        {
            var samples = new CurveSample[positions.Length];
            for (var i = 0; i < positions.Length; i++)
            {
                var next = positions[math.min(i + 1, positions.Length - 1)];
                var previous = positions[math.max(i - 1, 0)];
                var forward = i + 1 < positions.Length ? math.normalize(next - positions[i]) : math.normalize(positions[i] - previous);
                samples[i] = new CurveSample { Position = positions[i], Forward = forward, Up = new float3(0f, 1f, 0f), Size = 1f, Color = Color.white, Percent = i / (positions.Length - 1.0) };
            }
            return samples;
        }

        static SweepRing[] Rings(CurveSample[] samples, SweepSettings settings, out int strips)
        {
            using var input = new NativeArray<CurveSample>(samples, Allocator.Temp);
            var rings = new UnsafeList<SweepRing>(0, Allocator.Temp);
            SweepRings.Build((CurveSample*)input.GetUnsafeReadOnlyPtr(), input.Length, settings, &rings, out strips);
            var output = new SweepRing[rings.Length];
            for (var i = 0; i < output.Length; i++) output[i] = rings[i];
            rings.Dispose();
            return output;
        }

        [Test]
        public void SweepRingsDuplicateCornersAndMeasureU()
        {
            var samples = Samples(new[] { new float3(0f, 0f, 0f), new float3(1f, 0f, 0f), new float3(3f, 0f, 0f), new float3(3f, 0f, 2f), new float3(3f, 0f, 5f) });
            var settings = new SweepSettings { Size = 1f, Color = new float4(1f), UVMode = UVMode.UniformClip, DuplicateCorners = true, MiterCorners = true, ClipSpan = 1.0 };
            var rings = Rings(samples, settings, out var strips);
            Assert.That(rings.Length, Is.EqualTo(6));
            Assert.That(strips, Is.EqualTo(4));
            Assert.That(rings[3].Strip, Is.EqualTo(-1));
            Assert.That(rings[2].U, Is.EqualTo(3f).Within(1e-5f));
            Assert.That(rings[3].U, Is.EqualTo(3f).Within(1e-5f));
            Assert.That(rings[5].U, Is.EqualTo(8f).Within(1e-5f));
            Assert.That(rings[2].SpeedU, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(math.distance(rings[2].Forward, new float3(1f, 0f, 0f)), Is.LessThan(1e-5f));
            Assert.That(math.distance(rings[3].Forward, new float3(0f, 0f, 1f)), Is.LessThan(1e-5f));
            Assert.That(math.lengthsq(rings[2].Miter), Is.GreaterThan(0f));
            Assert.That(math.lengthsq(rings[1].Miter), Is.EqualTo(0f));
            settings.DuplicateCorners = false;
            settings.UVMode = UVMode.Clamp;
            settings.ClipFrom = 0.2;
            settings.ClipSpan = 0.5;
            rings = Rings(samples, settings, out strips);
            Assert.That(rings.Length, Is.EqualTo(5));
            Assert.That(strips, Is.EqualTo(4));
            Assert.That(rings[4].U, Is.EqualTo(0.7f).Within(1e-5f));
            Assert.That(rings[2].SpeedU, Is.EqualTo(4f / 0.25f).Within(1e-3f));
        }

        [Test]
        public void SweepRingsApplyMeshScaleKeysAndRotation()
        {
            var samples = Samples(new[] { new float3(0f, 0f, 0f), new float3(1f, 0f, 0f), new float3(2f, 0f, 0f) });
            var keys = new NativeArray<MeshScaleKey>(1, Allocator.Temp);
            keys[0] = new MeshScaleKey(new ModifierRegion(0.4, 0.6), new float3(2f, 3f, 4f));
            var settings = new SweepSettings { Size = 2f, Color = new float4(1f), ScaleKeys = (MeshScaleKey*)keys.GetUnsafePtr(), ScaleKeyCount = 1, ScaleBlend = 1f, Rotation = math.radians(90f), Offset = new float3(0f, 1f, 0f), ClipSpan = 1.0 };
            var rings = Rings(samples, settings, out _);
            keys.Dispose();
            Assert.That(math.all(rings[1].Scale == new float3(2f, 3f, 4f)), Is.True);
            Assert.That(math.all(rings[0].Scale == new float3(1f)), Is.True);
            Assert.That(rings[1].Radius, Is.EqualTo(1f));
            Assert.That(math.abs(rings[1].Up.z), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(math.distance(rings[1].Position, new float3(1f, 0f, 0f) + rings[1].Up), Is.LessThan(1e-5f));
        }
    }
}
