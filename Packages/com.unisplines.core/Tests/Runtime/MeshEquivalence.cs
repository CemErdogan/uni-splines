using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    unsafe delegate void ReferenceGenerate(in MeshTarget target, float* signMargins);

    static unsafe class MeshEquivalence
    {
        const float PositionTolerance = 1e-5f;
        const float DirectionTolerance = 1e-5f;
        const float UvTolerance = 1.2e-7f;
        const float SignMargin = 1e-4f;
        const float RecalculatedTolerance = 1e-3f;

        public static bool Compare(SplineMeshGenerator generator, ReferenceGenerate reference, bool degenerate, string label, int uvUlps)
        {
            var counts = generator.PreparedCounts;
            if (counts.Vertices <= 0 || counts.Indices <= 0) return false;
            var copies = generator.AppliesSurfaceOptions && generator.DoubleSided ? 2 : 1;
            var tangents = generator.CalculateTangents || !generator.AppliesSurfaceOptions;
            var freshVertices = new NativeArray<MeshVertex>(counts.Vertices * copies, Allocator.TempJob);
            var referenceVertices = new NativeArray<MeshVertex>(counts.Vertices * copies, Allocator.TempJob);
            var checkVertices = new NativeArray<MeshVertex>(counts.Vertices * copies, Allocator.TempJob);
            var freshIndices = new NativeArray<int>(counts.Indices * copies, Allocator.TempJob);
            var referenceIndices = new NativeArray<int>(counts.Indices * copies, Allocator.TempJob);
            var checkIndices = new NativeArray<int>(counts.Indices * copies, Allocator.TempJob);
            var results = new NativeArray<MeshResult>(3, Allocator.TempJob);
            var margins = new NativeArray<float>(counts.Vertices, Allocator.TempJob);
            try
            {
                var result = (MeshResult*)results.GetUnsafePtr();
                for (var k = 0; k < 3; k++) result[k].IndexCount = counts.Indices;
                var fresh = generator.CreateTarget((MeshVertex*)freshVertices.GetUnsafePtr(), (int*)freshIndices.GetUnsafePtr(), result);
                var original = generator.CreateTarget((MeshVertex*)referenceVertices.GetUnsafePtr(), (int*)referenceIndices.GetUnsafePtr(), result + 1);
                var check = generator.CreateTarget((MeshVertex*)checkVertices.GetUnsafePtr(), (int*)checkIndices.GetUnsafePtr(), result + 2);
                generator.Generate(fresh, generator.Multithreaded).Complete();
                reference(original, (float*)margins.GetUnsafePtr());
                AssertVertices(freshVertices, referenceVertices, margins, counts.Vertices, tangents, DirectionTolerance, uvUlps, label + " job");
                if (!tangents) AssertNoTangents(freshVertices, counts.Vertices, label + " job");
                var indexCount = counts.Indices;
                if (counts.DynamicIndexCount)
                {
                    Assert.That(result[0].IndexCount, Is.EqualTo(result[1].IndexCount), label + " job index count");
                    indexCount = result[1].IndexCount;
                }
                Assert.That(UnsafeUtility.MemCmp(fresh.Indices, original.Indices, (long)indexCount * sizeof(int)), Is.EqualTo(0), label + " job indices");
                NativeArray<MeshVertex>.Copy(referenceVertices, checkVertices);
                NativeArray<int>.Copy(referenceIndices, checkIndices);
                result[2].IndexCount = result[1].IndexCount;
                var finish = generator.CreateFinishJob(fresh, counts, generator.Multithreaded);
                finish.Run();
                var isolated = Finish(finish, check);
                isolated.BoundsWritten = false;
                isolated.Run();
                ReferenceMeshFinishJob.From(Finish(finish, original)).Run();
                AssertResults(result[2], result[1], check.Indices, original.Indices, label + " finish");
                AssertVertices(checkVertices, referenceVertices, margins, result[1].VertexCount, tangents, DirectionTolerance, uvUlps, label + " finish");
                AssertResults(result[0], result[1], fresh.Indices, original.Indices, label + " final");
                var recalculated = generator.AppliesSurfaceOptions && generator.NormalMethod == NormalMethod.Recalculate;
                var normalTolerance = !recalculated ? DirectionTolerance : degenerate ? float.MaxValue : RecalculatedTolerance;
                AssertVertices(freshVertices, referenceVertices, margins, result[1].VertexCount, true, normalTolerance, uvUlps, label + " final");
                var built = generator.Vertices;
                Assert.That(built.Length, Is.EqualTo(result[0].VertexCount), label + " built count");
                for (var i = 0; i < built.Length; i++)
                {
                    var x = built[i];
                    var y = freshVertices[i];
                    Assert.That(math.all(x.Position == y.Position) && math.all(x.Normal == y.Normal) && math.all(math.asuint(x.Tangent) == math.asuint(y.Tangent)) && math.all(x.Uv == y.Uv) && x.Color == y.Color, Is.True, $"{label} built vertex {i}");
                }
                Assert.That(UnsafeUtility.MemCmp(generator.RawIndices.GetUnsafeReadOnlyPtr(), fresh.Indices, IndexBytes(result[0])), Is.EqualTo(0), label + " built indices");
                var bounds = generator.Mesh.bounds;
                AssertNear(bounds.min, result[1].Min, Tolerance(result[1].Min), label + " built bounds min");
                AssertNear(bounds.max, result[1].Max, Tolerance(result[1].Max), label + " built bounds max");
                return true;
            }
            finally
            {
                freshVertices.Dispose();
                referenceVertices.Dispose();
                checkVertices.Dispose();
                freshIndices.Dispose();
                referenceIndices.Dispose();
                checkIndices.Dispose();
                results.Dispose();
                margins.Dispose();
            }
        }

        static MeshFinishJob Finish(MeshFinishJob job, in MeshTarget target)
        {
            job.Vertices = target.Vertices;
            job.Indices = target.Indices;
            job.Result = target.Result;
            return job;
        }

        static long IndexBytes(in MeshResult result)
        {
            return (long)result.IndexCount * (result.Uses16BitIndices != 0 ? 2 : 4);
        }

        static void AssertResults(in MeshResult actual, in MeshResult expected, int* actualIndices, int* expectedIndices, string label)
        {
            Assert.That(actual.VertexCount, Is.EqualTo(expected.VertexCount), label);
            Assert.That(actual.IndexCount, Is.EqualTo(expected.IndexCount), label);
            Assert.That(actual.Uses16BitIndices, Is.EqualTo(expected.Uses16BitIndices), label);
            AssertNear(actual.Min, expected.Min, Tolerance(expected.Min), label + " bounds min");
            AssertNear(actual.Max, expected.Max, Tolerance(expected.Max), label + " bounds max");
            Assert.That(UnsafeUtility.MemCmp(actualIndices, expectedIndices, IndexBytes(expected)), Is.EqualTo(0), label + " indices");
        }

        static float Tolerance(float3 value)
        {
            return PositionTolerance * math.max(1f, math.cmax(math.abs(value)));
        }

        static void AssertNear(float3 actual, float3 expected, float tolerance, string label)
        {
            if (math.any(math.abs(actual - expected) > tolerance)) Assert.Fail($"{label}: {actual} against {expected}");
        }

        static int Ulps(float2 actual, float2 expected)
        {
            return math.max(Ulps(actual.x, expected.x), Ulps(actual.y, expected.y));
        }

        static int Ulps(float actual, float expected)
        {
            if (math.abs(actual - expected) <= UvTolerance) return 0;
            var a = math.asint(actual);
            var b = math.asint(expected);
            return (a ^ b) < 0 ? int.MaxValue : math.abs(a - b);
        }

        static void AssertNoTangents(NativeArray<MeshVertex> vertices, int count, string label)
        {
            for (var i = 0; i < count; i++)
            {
                if (math.any(math.asuint(vertices[i].Tangent) != 0u)) Assert.Fail($"{label} tangent {i} not cleared: {vertices[i].Tangent}");
            }
        }

        static void AssertVertices(NativeArray<MeshVertex> actual, NativeArray<MeshVertex> expected, NativeArray<float> margins, int count, bool tangents, float normalTolerance, int uvUlps, string label)
        {
            for (var i = 0; i < count; i++)
            {
                var a = actual[i];
                var b = expected[i];
                AssertNear(a.Position, b.Position, Tolerance(b.Position), $"{label} position {i}");
                AssertNear(a.Normal, b.Normal, normalTolerance, $"{label} normal {i}");
                if (tangents)
                {
                    AssertNear(a.Tangent.xyz, b.Tangent.xyz, normalTolerance, $"{label} tangent {i}");
                    if (a.Tangent.w != b.Tangent.w && margins[i % margins.Length] >= SignMargin) Assert.Fail($"{label} tangent sign {i}: {a.Tangent.w} against {b.Tangent.w}");
                }
                var ulps = Ulps(a.Uv, b.Uv);
                if (ulps > uvUlps) Assert.Fail($"{label} uv {i}: {a.Uv} against {b.Uv}, {ulps} ulps");
                if (a.Color != b.Color) Assert.Fail($"{label} color {i}");
            }
        }
    }
}
