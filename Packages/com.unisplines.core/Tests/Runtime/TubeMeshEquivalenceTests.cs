using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class TubeMeshEquivalenceTests : MeshFixture
    {
        const float PositionTolerance = 1e-5f;
        const float DirectionTolerance = 1e-5f;
        const float UvTolerance = 1.2e-7f;
        const float SignMargin = 1e-4f;
        const float RecalculatedTolerance = 1e-3f;

        static readonly ModifierRegion Middle = new ModifierRegion(0.2, 0.7, 0.3f, 0.7f);

        SplineTube Scenario(int scenario)
        {
            var closed = scenario == 2 || scenario == 3;
            var points = closed ? Circle() : scenario == 11 ? MeshTestUtility.Corner() : MeshTestUtility.Wave(6);
            var spline = CreateSpline(points, scenario == 11 ? SplineType.Linear : SplineType.CatmullRom, 10, closed);
            var tube = CreateGenerator<SplineTube>(spline);
            tube.Size = 0.4f;
            switch (scenario)
            {
                case 1:
                    tube.SetGap(0.3, 0.6);
                    break;
                case 3:
                    tube.SetGap(0.85, 0.95);
                    break;
                case 4:
                    tube.UVScale = new float2(2f, 0.5f);
                    tube.UVOffset = new float2(0.3f, -0.2f);
                    tube.UVRotation = 30f;
                    tube.UVTwist = 0.7f;
                    tube.CapUVScale = 0.8f;
                    tube.UVMode = UVMode.Clamp;
                    break;
                case 5:
                    tube.UVMode = UVMode.UniformClamp;
                    tube.SetClipRange(0.1, 0.9);
                    tube.UVScale = new float2(1.5f, 3f);
                    break;
                case 6:
                    tube.UVMode = UVMode.UniformClip;
                    tube.UVScale = new float2(0f, 1f);
                    tube.UVRotation = 90f;
                    break;
                case 7:
                    tube.SizeModifier.AddKey(new SizeKey(Middle, 2f));
                    tube.ColorModifier.AddKey(new ColorKey(Middle, Color.red));
                    tube.Color = new Color(0.2f, 0.6f, 0.9f, 0.5f);
                    tube.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.4, 0.9), new float3(2f, 0.5f, 1f)) };
                    break;
                case 8:
                    tube.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    tube.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    break;
                case 9:
                    tube.MeshScaleRegion.Keys = new[]
                    {
                        new MeshScaleKey(new ModifierRegion(0.1, 0.4), new float3(0f, 1f, 1f)),
                        new MeshScaleKey(new ModifierRegion(0.6, 0.9), new float3(1f, 0f, 1f))
                    };
                    break;
                case 13:
                    tube.OffsetModifier.AddKey(new OffsetKey(Middle, new float2(0.3f, -0.2f)));
                    tube.RotationModifier.AddKey(new RotationKey(Middle, new float3(10f, 20f, 40f)));
                    break;
                case 12:
                    tube.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    tube.transform.localScale = new Vector3(-1.5f, 0.5f, 2f);
                    tube.UVScale = new float2(-2f, 1.5f);
                    tube.UVMode = UVMode.UniformClip;
                    break;
                case 10:
                    tube.Revolve = 270f;
                    tube.Offset = new float3(0.2f, 0.1f, 0f);
                    tube.Rotation = 30f;
                    tube.DoubleSided = true;
                    tube.FlipFaces = true;
                    break;
            }
            return tube;
        }

        static ControlPoint[] Circle()
        {
            var points = new ControlPoint[6];
            for (var i = 0; i < points.Length; i++)
            {
                var angle = 2f * math.PI * i / points.Length;
                points[i] = new ControlPoint(new float3(4f * math.cos(angle), 0f, 4f * math.sin(angle)));
            }
            return points;
        }

        [Test]
        public void MatchesReferenceImplementation([Values(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13)] int scenario, [Values(3, 8, 16)] int sides)
        {
            var tube = Scenario(scenario);
            tube.Sides = sides;
            var compared = 0;
            for (var cap = 0; cap < 3; cap++)
            {
                for (var options = 0; options < 8; options++)
                {
                    tube.CapMode = (TubeCapMode)cap;
                    tube.Multithreaded = (options & 1) != 0;
                    tube.CalculateTangents = (options & 2) != 0;
                    tube.NormalMethod = (options & 4) != 0 ? NormalMethod.Recalculate : NormalMethod.SplineNormals;
                    tube.RebuildImmediate();
                    if (Compare(tube, scenario == 9, $"scenario {scenario} sides {sides} cap {(TubeCapMode)cap} options {options}")) compared++;
                }
            }
            Assert.That(compared, Is.EqualTo(24));
        }

        static bool Compare(SplineTube tube, bool degenerate, string label)
        {
            var job = tube.CreateJob(default);
            var columns = job.Sides + 1;
            var vertexCount = (job.RingCount + job.CapCount * job.CapRows) * columns + job.CapCount;
            var indexCount = job.BodyIndexCount + job.CapCount * job.CapIndexCount;
            if (vertexCount == 0 || indexCount == 0) return false;
            var copies = tube.DoubleSided ? 2 : 1;
            var freshVertices = new NativeArray<MeshVertex>(vertexCount * copies, Allocator.TempJob);
            var referenceVertices = new NativeArray<MeshVertex>(vertexCount * copies, Allocator.TempJob);
            var checkVertices = new NativeArray<MeshVertex>(vertexCount * copies, Allocator.TempJob);
            var freshIndices = new NativeArray<int>(indexCount * copies, Allocator.TempJob);
            var referenceIndices = new NativeArray<int>(indexCount * copies, Allocator.TempJob);
            var checkIndices = new NativeArray<int>(indexCount * copies, Allocator.TempJob);
            var results = new NativeArray<MeshResult>(3, Allocator.TempJob);
            var margins = new NativeArray<float>(vertexCount, Allocator.TempJob);
            try
            {
                var result = (MeshResult*)results.GetUnsafePtr();
                var fresh = Target(tube, freshVertices, freshIndices, result);
                var reference = Target(tube, referenceVertices, referenceIndices, result + 1);
                var check = Target(tube, checkVertices, checkIndices, result + 2);
                tube.Generate(fresh, tube.Multithreaded).Complete();
                ReferenceTubeMeshJob.From(job, reference, (float*)margins.GetUnsafePtr()).Run();
                AssertVertices(freshVertices, referenceVertices, margins, vertexCount, tube.CalculateTangents, DirectionTolerance, label + " job");
                AssertIndices(fresh.Indices, reference.Indices, indexCount, label + " job");
                NativeArray<MeshVertex>.Copy(referenceVertices, checkVertices);
                NativeArray<int>.Copy(referenceIndices, checkIndices);
                var rows = job.RingCount + job.CapCount * job.CapRows;
                var gapped = tube.GapFrom < tube.GapTo;
                var finish = new MeshFinishJob
                {
                    SubMeshStarts = tube.SubMeshStarts.GetUnsafePtr(),
                    SubMeshCount = tube.SubMeshStarts.Length,
                    VertexCount = vertexCount,
                    IndexCount = indexCount,
                    SeamRowWidth = columns,
                    SeamRowCount = tube.Revolve >= 360f ? rows : 0,
                    LoopRowWidth = !gapped && tube.WeldsLoop(job.RingCount) ? columns : 0,
                    RecalculateNormals = tube.NormalMethod == NormalMethod.Recalculate,
                    CalculateTangents = tube.CalculateTangents,
                    FlipFaces = tube.FlipFaces,
                    DoubleSided = tube.DoubleSided
                };
                Finish(finish, fresh).Run();
                Finish(finish, check).Run();
                ReferenceMeshFinishJob.From(Finish(finish, reference)).Run();
                AssertResults(result[2], result[1], check.Indices, reference.Indices, label + " finish");
                AssertVertices(checkVertices, referenceVertices, margins, result[1].VertexCount, tube.CalculateTangents, DirectionTolerance, label + " finish");
                AssertResults(result[0], result[1], fresh.Indices, reference.Indices, label + " final");
                var recalculated = tube.NormalMethod == NormalMethod.Recalculate;
                var normalTolerance = !recalculated ? DirectionTolerance : degenerate ? float.MaxValue : RecalculatedTolerance;
                AssertVertices(freshVertices, referenceVertices, margins, result[1].VertexCount, true, normalTolerance, label + " final");
                var built = tube.Vertices;
                Assert.That(built.Length, Is.EqualTo(result[0].VertexCount), label + " built count");
                for (var i = 0; i < built.Length; i++)
                {
                    var x = built[i];
                    var y = freshVertices[i];
                    Assert.That(math.all(x.Position == y.Position) && math.all(x.Normal == y.Normal) && math.all(x.Tangent == y.Tangent) && math.all(x.Uv == y.Uv) && x.Color == y.Color, Is.True, $"{label} built vertex {i}");
                }
                Assert.That(UnsafeUtility.MemCmp(tube.RawIndices.GetUnsafeReadOnlyPtr(), fresh.Indices, IndexBytes(result[0])), Is.EqualTo(0), label + " built indices");
                var bounds = tube.Mesh.bounds;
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

        static MeshTarget Target(SplineTube tube, NativeArray<MeshVertex> vertices, NativeArray<int> indices, MeshResult* result)
        {
            return tube.CreateTarget((MeshVertex*)vertices.GetUnsafePtr(), (int*)indices.GetUnsafePtr(), result);
        }

        static float Tolerance(float3 value)
        {
            return PositionTolerance * math.max(1f, math.cmax(math.abs(value)));
        }

        static void AssertNear(float3 actual, float3 expected, float tolerance, string label)
        {
            if (math.any(math.abs(actual - expected) > tolerance)) Assert.Fail($"{label}: {actual} against {expected}");
        }

        static void AssertVertices(NativeArray<MeshVertex> actual, NativeArray<MeshVertex> expected, NativeArray<float> margins, int count, bool tangents, float normalTolerance, string label)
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
                if (math.any(math.abs(a.Uv - b.Uv) > UvTolerance)) Assert.Fail($"{label} uv {i}: {a.Uv} against {b.Uv}");
                if (a.Color != b.Color) Assert.Fail($"{label} color {i}");
            }
        }

        static void AssertIndices(int* actual, int* expected, int count, string label)
        {
            for (var i = 0; i < count; i++)
            {
                if (actual[i] != expected[i]) Assert.Fail($"{label} index {i}: {actual[i]} against {expected[i]}");
            }
        }
    }
}
