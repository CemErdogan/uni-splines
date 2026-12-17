using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public unsafe class TubeMeshBenchmarks
    {
        const int Ropes = 20;
        const int RopePoints = 40;
        const int Repeats = 15;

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

        SplineTube CreateTube(int points, int sampleRate, float3 offset, int sides, TubeCapMode cap, bool multithreaded)
        {
            var splineObject = new GameObject("Spline");
            _objects.Add(splineObject);
            var spline = splineObject.AddComponent<SplineContainer>();
            spline.SampleRate = sampleRate;
            var controls = BenchmarkSplines.Points(points);
            for (var i = 0; i < controls.Length; i++) controls[i].Position += offset;
            spline.SetPoints(controls, SplineSpace.Local);
            spline.RebuildImmediate();
            var tubeObject = new GameObject("Tube");
            _objects.Add(tubeObject);
            var tube = tubeObject.AddComponent<SplineTube>();
            tube.Spline = spline;
            tube.Size = 0.3f;
            tube.Sides = sides;
            tube.CapMode = cap;
            tube.Multithreaded = multithreaded;
            tube.RebuildImmediate();
            return tube;
        }

        [Test, Performance]
        public void RopeTubes([Values(10, 2)] int sampleRate, [Values] bool multithreaded, [Values] bool tangents)
        {
            var tubes = new SplineTube[Ropes];
            for (var i = 0; i < Ropes; i++)
            {
                tubes[i] = CreateTube(RopePoints, sampleRate, new float3(0f, 0f, 3f * i), 8, TubeCapMode.Flat, multithreaded);
                tubes[i].CalculateTangents = tangents;
                tubes[i].RebuildImmediate();
            }
            Measure(tubes, $"tube-ropes-{Ropes}x{RopePoints}-rate{sampleRate}-8sides-flat-{(multithreaded ? "parallel" : "single")}{(tangents ? "" : "-no-tangents")}");
        }

        [Test, Performance]
        public void TubeShapes([Values(TubeCapMode.Round, TubeCapMode.Flat)] TubeCapMode cap, [Values(16, 32)] int sides, [Values] bool gap, [Values] bool multithreaded)
        {
            var tube = CreateTube(1001, 10, float3.zero, sides, cap, multithreaded);
            if (gap) tube.SetGap(0.4, 0.6);
            tube.RebuildImmediate();
            Measure(new[] { tube }, $"tube-10000x{sides}-{cap}{(gap ? "-gap" : "")}-{(multithreaded ? "parallel" : "single")}".ToLowerInvariant());
        }

        [Test, Performance]
        public void TinyTubes([Values(8, 32)] int rings, [Values] bool tangents)
        {
            const int count = 200;
            var tubes = new SplineTube[count];
            for (var i = 0; i < count; i++)
            {
                tubes[i] = CreateTube(2, rings - 1, new float3(0f, 0f, 3f * i), 8, TubeCapMode.Flat, false);
                tubes[i].CalculateTangents = tangents;
                tubes[i].RebuildImmediate();
            }
            Assert.That(tubes[0].RingCount, Is.EqualTo(rings));
            var name = $"tube-tiny-{count}x{rings}rings-8sides-flat-single{(tangents ? "" : "-no-tangents")}";
            var job = Measure(tubes, name);
            BenchmarkSplines.Report($"{name}-job-per-tube", job / count, "us");
            var vertices = new NativeArray<MeshVertex>(tubes[0].VertexCount, Allocator.Persistent);
            var indices = new NativeArray<int>(tubes[0].TriangleCount * 3, Allocator.Persistent);
            var result = new NativeArray<MeshResult>(1, Allocator.Persistent);
            var targets = new MeshTarget[count];
            for (var i = 0; i < count; i++) targets[i] = tubes[i].CreateTarget((MeshVertex*)vertices.GetUnsafePtr(), (int*)indices.GetUnsafePtr(), (MeshResult*)result.GetUnsafePtr());
            var jobs = new TubeMeshJob[count];
            var create = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < count; i++) jobs[i] = tubes[i].CreateJob(targets[i]);
            });
            var generate = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < count; i++) tubes[i].Generate(targets[i], false);
            });
            var run = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < count; i++) jobs[i].Run();
            });
            var direct = BenchmarkSplines.Median(() =>
            {
                fixed (TubeMeshJob* pointer = jobs)
                {
                    for (var i = 0; i < count; i++) DirectTube.Execute(pointer + i);
                }
            });
            vertices.Dispose();
            indices.Dispose();
            result.Dispose();
            BenchmarkSplines.Report($"{name}-create-job-per-tube", create * 1000.0 / count, "us");
            BenchmarkSplines.Report($"{name}-generate-per-tube", generate * 1000.0 / count, "us");
            BenchmarkSplines.Report($"{name}-run-prebuilt-job-per-tube", run * 1000.0 / count, "us");
            BenchmarkSplines.Report($"{name}-direct-call-prebuilt-job-per-tube", direct * 1000.0 / count, "us");
            var empty = new EmptyJob();
            var emptyRun = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < count; i++) empty.Run();
            });
            BenchmarkSplines.Report("empty-ijob-run-per-call", emptyRun * 1000.0 / count, "us");
            var value = new NativeArray<int>(1, Allocator.Persistent);
            var pointer = (int*)value.GetUnsafePtr();
            var emptyCall = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < count; i++) EmptyBurst.Touch(pointer);
            });
            value.Dispose();
            BenchmarkSplines.Report("empty-burst-direct-call-per-call", emptyCall * 1000.0 / count, "us");
        }

        [Unity.Burst.BurstCompile]
        static class DirectTube
        {
            [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Medium, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
            public static void Execute(TubeMeshJob* job)
            {
                job->Execute();
            }
        }

        [Unity.Burst.BurstCompile]
        static class EmptyBurst
        {
            [Unity.Burst.BurstCompile(CompileSynchronously = true)]
            public static void Touch(int* value)
            {
                *value += 1;
            }
        }

        [Unity.Burst.BurstCompile(CompileSynchronously = true)]
        struct EmptyJob : IJob
        {
            public void Execute()
            {
            }
        }

        static double Measure(SplineTube[] tubes, string name)
        {
            var rebuild = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < tubes.Length; i++) tubes[i].RebuildImmediate();
            });
            var vertexCount = 0;
            var indexCount = 0;
            for (var i = 0; i < tubes.Length; i++)
            {
                vertexCount = math.max(vertexCount, tubes[i].VertexCount);
                indexCount = math.max(indexCount, tubes[i].TriangleCount * 3);
            }
            var vertices = new NativeArray<MeshVertex>(vertexCount, Allocator.Persistent);
            var indices = new NativeArray<int>(indexCount, Allocator.Persistent);
            var result = new NativeArray<MeshResult>(1, Allocator.Persistent);
            var times = new double[Repeats];
            var finishTimes = new double[Repeats];
            try
            {
                for (var repeat = -2; repeat < Repeats; repeat++)
                {
                    var start = Stopwatch.GetTimestamp();
                    for (var i = 0; i < tubes.Length; i++)
                    {
                        var target = tubes[i].CreateTarget((MeshVertex*)vertices.GetUnsafePtr(), (int*)indices.GetUnsafePtr(), (MeshResult*)result.GetUnsafePtr());
                        tubes[i].Generate(target, tubes[i].Multithreaded).Complete();
                    }
                    if (repeat >= 0) times[repeat] = (Stopwatch.GetTimestamp() - start) * 1000000.0 / Stopwatch.Frequency;
                }
                for (var repeat = -2; repeat < Repeats; repeat++)
                {
                    long ticks = 0;
                    for (var i = 0; i < tubes.Length; i++)
                    {
                        var target = tubes[i].CreateTarget((MeshVertex*)vertices.GetUnsafePtr(), (int*)indices.GetUnsafePtr(), (MeshResult*)result.GetUnsafePtr());
                        tubes[i].Generate(target, tubes[i].Multithreaded).Complete();
                        var finish = tubes[i].CreateFinishJob(target, tubes[i].PreparedCounts, tubes[i].Multithreaded);
                        var start = Stopwatch.GetTimestamp();
                        finish.Run();
                        ticks += Stopwatch.GetTimestamp() - start;
                    }
                    if (repeat >= 0) finishTimes[repeat] = ticks * 1000000.0 / Stopwatch.Frequency;
                }
            }
            finally
            {
                vertices.Dispose();
                indices.Dispose();
                result.Dispose();
            }
            System.Array.Sort(times);
            BenchmarkSplines.Report($"{name}-rebuild", rebuild * 1000.0, "us");
            BenchmarkSplines.Report($"{name}-job", times[Repeats / 2], "us");
            System.Array.Sort(finishTimes);
            BenchmarkSplines.Report($"{name}-finish", finishTimes[Repeats / 2], "us");
            BenchmarkSplines.ReportAlloc($"{name}-rebuild", () =>
            {
                for (var i = 0; i < tubes.Length; i++) tubes[i].RebuildImmediate();
            }, 3);
            var total = 0;
            for (var i = 0; i < tubes.Length; i++) total += tubes[i].VertexCount;
            UnityEngine.Debug.Log($"[perf] {name}-size {total} vertices");
            return times[Repeats / 2];
        }
    }
}
