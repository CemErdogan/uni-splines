using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines.Tests.Performance
{
    public class MeshBenchmarks
    {
        const int SampleRate = 10;
        const int GrowFrom = 100;
        const int GrowSteps = 64;
        const int GrowWarmup = 4;
        const MeshUpdateFlags Flags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontRecalculateBounds;

        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        SplineContainer CreateSpline(int samples, float3 offset = default)
        {
            var gameObject = new GameObject("Benchmark Spline");
            _objects.Add(gameObject);
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.SampleRate = SampleRate;
            var points = BenchmarkSplines.Points(samples / SampleRate + 1);
            for (var i = 0; i < points.Length; i++) points[i].Position += offset;
            spline.SetPoints(points, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        T CreateGenerator<T>(SplineContainer spline) where T : SplineMeshGenerator
        {
            var gameObject = new GameObject(typeof(T).Name);
            _objects.Add(gameObject);
            var generator = gameObject.AddComponent<T>();
            generator.Spline = spline;
            generator.Size = 0.3f;
            generator.RebuildImmediate();
            return generator;
        }

        static void Measure(SplineMeshGenerator generator, string name)
        {
            for (var threaded = 0; threaded < 2; threaded++)
            {
                generator.Multithreaded = threaded == 1;
                var generate = new double[15];
                var upload = new double[15];
                var index = 0;
                var total = BenchmarkSplines.Median(() =>
                {
                    generator.RebuildImmediate();
                    if (index < generate.Length)
                    {
                        generate[index] = generator.GenerateTicks * 1000.0 / Stopwatch.Frequency;
                        upload[index] = generator.UploadTicks * 1000.0 / Stopwatch.Frequency;
                    }
                    index++;
                });
                System.Array.Sort(generate);
                System.Array.Sort(upload);
                var mode = threaded == 1 ? "parallel" : "single";
                BenchmarkSplines.Report($"{name}-{mode}-rebuild", total, "ms");
                BenchmarkSplines.Report($"{name}-{mode}-job", generate[generate.Length / 2], "ms");
                BenchmarkSplines.Report($"{name}-{mode}-upload", upload[upload.Length / 2], "ms");
                BenchmarkSplines.ReportAlloc($"{name}-{mode}-rebuild", () => generator.RebuildImmediate(), 3);
            }
            UnityEngine.Debug.Log($"[perf] {name}-size {generator.VertexCount} vertices {generator.TriangleCount} triangles");
        }

        [Test, Performance]
        public void TubeRebuild([Values(1000, 10000)] int samples)
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(samples));
            tube.Sides = 16;
            Measure(tube, $"tube-{samples}x16");
            Assert.That(tube.VertexCount, Is.GreaterThan(samples * 16));
        }

        [Test, Performance]
        public void GrowAndRebuildTube([Values] bool multithreaded)
        {
            var spline = CreateSpline((GrowFrom - GrowWarmup - 1) * SampleRate);
            var tube = CreateGenerator<SplineTube>(spline);
            tube.Sides = 16;
            tube.Multithreaded = multithreaded;
            System.Action grow = () =>
            {
                spline.AddPoint(new ControlPoint(BenchmarkSplines.PointPosition(spline.PointCount)), SplineSpace.Local);
                spline.RebuildImmediate();
                tube.RebuildImmediate();
            };
            for (var i = 1; i < GrowWarmup; i++) grow();
            var vertices = tube.VertexCount;
            BenchmarkSplines.ReportAlloc($"tube-grow-{GrowFrom}-to-{GrowFrom + GrowSteps}x16-{(multithreaded ? "parallel" : "single")}", grow, GrowSteps);
            UnityEngine.Debug.Log($"[perf] tube-grow-{(multithreaded ? "parallel" : "single")}-size {GrowFrom} points {vertices + 17 * SampleRate} vertices before the window, {spline.PointCount} points {tube.VertexCount} vertices after");
            Assert.That(spline.PointCount, Is.EqualTo(GrowFrom + GrowSteps));
            Assert.That(tube.VertexCount - vertices, Is.EqualTo((GrowSteps + 1) * SampleRate * 17));
        }

        [Test, Performance]
        public void PathRebuild()
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(10000));
            path.Slices = 4;
            Measure(path, "path-10000x4");
            Assert.That(path.VertexCount, Is.GreaterThan(10000 * 5));
        }

        [Test, Performance]
        public void LineRebuild()
        {
            var line = CreateGenerator<SplineLine>(CreateSpline(10000));
            Measure(line, "line-10000");
            Assert.That(line.VertexCount, Is.GreaterThan(10000 * 2));
        }

        [Test, Performance]
        public void SetBufferDataAgainstWritableMeshData()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(10000));
            tube.Sides = 16;
            tube.RebuildImmediate();
            var vertices = tube.Vertices;
            var vertexCount = vertices.Length;
            var indexCount = tube.TriangleCount * 3;
            var indices = tube.RawIndices;
            var mesh = new Mesh();
            _objects.Add(mesh);
            mesh.MarkDynamic();
            var bounds = tube.Mesh.bounds;
            mesh.SetVertexBufferParams(vertexCount, SplineMeshGenerator.VertexLayout);
            mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
            mesh.subMeshCount = 1;
            var direct = BenchmarkSplines.Median(() =>
            {
                mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, Flags);
                mesh.SetIndexBufferData(indices, 0, 0, indexCount, Flags);
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, indexCount) { bounds = bounds, vertexCount = vertexCount }, Flags);
                mesh.bounds = bounds;
            });
            var writable = new Mesh();
            _objects.Add(writable);
            writable.MarkDynamic();
            var layout = new NativeArray<VertexAttributeDescriptor>(SplineMeshGenerator.VertexLayout, Allocator.Persistent);
            var copy = true;
            System.Action apply = () =>
            {
                var array = Mesh.AllocateWritableMeshData(1);
                var data = array[0];
                data.SetVertexBufferParams(vertexCount, layout);
                data.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
                if (copy)
                {
                    data.GetVertexData<MeshVertex>().CopyFrom(vertices);
                    NativeArray<int>.Copy(indices, data.GetIndexData<int>(), indexCount);
                }
                data.subMeshCount = 1;
                data.SetSubMesh(0, new SubMeshDescriptor(0, indexCount) { bounds = bounds, vertexCount = vertexCount }, Flags);
                Mesh.ApplyAndDisposeWritableMeshData(array, writable, Flags);
                writable.bounds = bounds;
            };
            var withCopy = BenchmarkSplines.Median(apply);
            copy = false;
            var withoutCopy = BenchmarkSplines.Median(apply);
            layout.Dispose();
            BenchmarkSplines.Report("tube-10000x16-upload-set-buffer-data", direct, "ms");
            BenchmarkSplines.Report("tube-10000x16-upload-writable-mesh-data-with-copy", withCopy, "ms");
            BenchmarkSplines.Report("tube-10000x16-upload-writable-mesh-data-job-writes-in-place", withoutCopy, "ms");
            Assert.That(writable.vertexCount, Is.EqualTo(vertexCount));
        }

        [Test, Performance]
        public unsafe void EarClipping([Values(1000, 5000)] int count, [Values] bool concave)
        {
            var points = new NativeArray<double2>(count, Allocator.Persistent);
            var previous = new NativeArray<int>(count, Allocator.Persistent);
            var next = new NativeArray<int>(count, Allocator.Persistent);
            var reflex = new NativeArray<byte>(count, Allocator.Persistent);
            var triangles = new NativeArray<int>(count * 3, Allocator.Persistent);
            for (var i = 0; i < count; i++)
            {
                var angle = 2.0 * math.PI_DBL * i / count;
                var radius = concave ? (i % 2 == 0 ? 10.0 : 6.0) : 10.0;
                points[i] = new double2(math.cos(angle), math.sin(angle)) * radius;
            }
            var triangleCount = 0;
            var ms = BenchmarkSplines.Median(() => EarClippingBurst.Run((double2*)points.GetUnsafePtr(), count, (int*)previous.GetUnsafePtr(), (int*)next.GetUnsafePtr(), (byte*)reflex.GetUnsafePtr(), (int*)triangles.GetUnsafePtr(), out triangleCount));
            points.Dispose();
            previous.Dispose();
            next.Dispose();
            reflex.Dispose();
            triangles.Dispose();
            BenchmarkSplines.Report($"ear-clipping-{count}-{(concave ? "star" : "circle")}", ms * 1000.0, "us");
            Assert.That(triangleCount, Is.EqualTo(count - 2));
        }

        [Test, Performance]
        public void ExtrudeCopies()
        {
            var source = BoxMesh(61, 2f, 0.3f);
            _objects.Add(source);
            var extrude = CreateGenerator<SplineExtrude>(CreateSpline(10000));
            extrude.Size = 1f;
            var channel = extrude.AddChannel();
            channel.AddMesh(source);
            channel.Count = 1000;
            extrude.RebuildImmediate();
            Measure(extrude, $"extrude-1000x{source.vertexCount}");
            for (var threaded = 0; threaded < 2; threaded++)
            {
                extrude.Multithreaded = threaded == 1;
                var ms = BenchmarkSplines.Median(() => extrude.RebuildImmediate());
                BenchmarkSplines.Report($"extrude-1000x{source.vertexCount}-{(threaded == 1 ? "parallel" : "single")}-per-vertex", ms * 1e6 / extrude.VertexCount, "ns");
            }
            Assert.That(extrude.VertexCount, Is.EqualTo(1000 * source.vertexCount));
        }

        [Test, Performance]
        public void LoftRails()
        {
            var loft = CreateGenerator<SplineLoft>(CreateSpline(1000));
            for (var r = 1; r < 4; r++)
            {
                loft.AddRail(CreateSpline(1000, new float3(0f, r * 0.5f, r * 3f)));
            }
            loft.Subdivisions = 8;
            loft.RebuildImmediate();
            Measure(loft, "loft-4x1000x8");
            Assert.That(loft.RowCount, Is.EqualTo(3 * 9 + 1));
        }

        static Mesh BoxMesh(int segments, float length, float half)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            for (var side = 0; side < 4; side++)
            {
                var angle = side * math.PI * 0.5f;
                var a = new Vector2(math.cos(angle), math.sin(angle)) * half;
                var b = new Vector2(math.cos(angle + math.PI * 0.5f), math.sin(angle + math.PI * 0.5f)) * half;
                var normal = new Vector3(a.x + b.x, a.y + b.y, 0f).normalized;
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
                    indices.AddRange(new[] { r, r + 1, r + 2, r + 1, r + 3, r + 2 });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    [BurstCompile]
    static unsafe class EarClippingBurst
    {
        [BurstCompile]
        public static void Run([NoAlias] double2* points, int count, [NoAlias] int* previous, [NoAlias] int* next, [NoAlias] byte* reflex, [NoAlias] int* triangles, out int triangleCount)
        {
            UniSplines.EarClipping.Triangulate(points, count, previous, next, reflex, triangles, out triangleCount);
        }
    }
}
