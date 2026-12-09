using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public unsafe class DeformBenchmarks
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        static NativeArray<CurveSample> Samples(int count)
        {
            var samples = new NativeArray<CurveSample>(count, Allocator.Persistent);
            for (var i = 0; i < count; i++)
            {
                var theta = 3f * i / (count - 1);
                samples[i] = new CurveSample
                {
                    Position = new float3(10f * (1f - math.cos(theta)), 0f, 10f * math.sin(theta)),
                    Forward = new float3(math.sin(theta), 0f, math.cos(theta)),
                    Up = new float3(0f, 1f, 0f),
                    Size = 1f,
                    Color = Color.white,
                    Percent = i / (double)(count - 1)
                };
            }
            return samples;
        }

        SplineContainer Spline(int points)
        {
            var gameObject = new GameObject("Spline");
            _objects.Add(gameObject);
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.SampleRate = 10;
            spline.SetPoints(BenchmarkSplines.Points(points));
            spline.RebuildImmediate();
            return spline;
        }

        T User<T>(SplineContainer spline) where T : SplineConsumer
        {
            var gameObject = new GameObject(typeof(T).Name);
            _objects.Add(gameObject);
            var user = gameObject.AddComponent<T>();
            user.Spline = spline;
            user.RebuildImmediate();
            return user;
        }

        [Test, Performance]
        public void BendVertices([Values(10000, 100000)] int vertexCount)
        {
            var samples = Samples(257);
            var keys = new NativeArray<float>(samples.Length, Allocator.Persistent);
            var total = BendKernel.BuildKeys((CurveSample*)samples.GetUnsafePtr(), samples.Length, 1, (float*)keys.GetUnsafePtr());
            var curve = new BendCurve { Samples = (CurveSample*)samples.GetUnsafePtr(), Keys = (float*)keys.GetUnsafePtr(), Count = samples.Length, Min = 0f, KeyScale = total / 30f };
            var positions = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            var normals = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            var tangents = new NativeArray<float4>(vertexCount, Allocator.Persistent);
            var bentPositions = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            var bentNormals = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            var bentTangents = new NativeArray<float4>(vertexCount, Allocator.Persistent);
            var random = new Unity.Mathematics.Random(1);
            for (var i = 0; i < vertexCount; i++)
            {
                positions[i] = random.NextFloat3(new float3(-1f, -1f, 0f), new float3(1f, 1f, 30f));
                normals[i] = random.NextFloat3Direction();
                tangents[i] = new float4(random.NextFloat3Direction(), 1f);
            }
            var targets = new NativeArray<BendTargetData>(1, Allocator.Persistent);
            targets[0] = new BendTargetData { RestToAxis = float4x4.identity, RestNormal = float3x3.identity, WorldToLocal = float4x4.identity, LocalNormal = float3x3.identity, Sign = 1f, SizeWeight = 1f, Start = 0, Count = vertexCount };
            var job = new BendVertexJob
            {
                Curve = curve,
                Targets = (BendTargetData*)targets.GetUnsafePtr(),
                TargetCount = 1,
                Positions = positions,
                Normals = normals,
                Tangents = tangents,
                BentPositions = bentPositions,
                BentNormals = bentNormals,
                BentTangents = bentTangents
            };
            var single = BenchmarkSplines.Median(() => job.Run(vertexCount));
            var parallel = BenchmarkSplines.Median(() => job.Schedule(vertexCount, 512).Complete());
            BenchmarkSplines.Report($"bend-vertices-job-single-thread-{vertexCount}", single * 1e6 / vertexCount, "ns/vertex");
            BenchmarkSplines.Report($"bend-vertices-job-parallel-{vertexCount}", parallel * 1e6 / vertexCount, "ns/vertex");
            Assert.That(math.all(math.isfinite(bentPositions[vertexCount - 1])), Is.True);
            samples.Dispose();
            keys.Dispose();
            positions.Dispose();
            normals.Dispose();
            tangents.Dispose();
            bentPositions.Dispose();
            bentNormals.Dispose();
            bentTangents.Dispose();
            targets.Dispose();
        }

        [Test, Performance]
        public void PolygonCollider2DUpdate()
        {
            var spline = Spline(101);
            var polygon = User<SplinePolygonCollider2D>(spline);
            Assert.That(polygon.SampleCount, Is.GreaterThanOrEqualTo(1000));
            var surface = User<SplinePolygonCollider2D>(spline);
            surface.Mode = PolygonColliderMode.Surface;
            var edge = User<SplineEdgeCollider2D>(spline);
            var path = BenchmarkSplines.Median(() => polygon.RebuildImmediate());
            var fill = BenchmarkSplines.Median(() => surface.RebuildImmediate());
            var line = BenchmarkSplines.Median(() => edge.RebuildImmediate());
            var output = new NativeArray<float2>(2 * polygon.SampleCount, Allocator.Persistent);
            var samples = new NativeArray<CurveSample>(polygon.SampleCount, Allocator.Persistent);
            for (var i = 0; i < samples.Length; i++)
            {
                polygon.GetSample(i, out var sample);
                samples[i] = sample;
            }
            var matrix = float4x4.identity;
            var kernel = BenchmarkSplines.Median(() => Collider2DPoints.Outline((CurveSample*)samples.GetUnsafePtr(), samples.Length, matrix, 0.5f, 0f, 0, (float2*)output.GetUnsafePtr()));
            BenchmarkSplines.Report($"polygon-collider2d-path-update-{polygon.SampleCount}", path * 1000.0, "us");
            BenchmarkSplines.Report($"polygon-collider2d-surface-update-{surface.SampleCount}", fill * 1000.0, "us");
            BenchmarkSplines.Report($"edge-collider2d-update-{edge.SampleCount}", line * 1000.0, "us");
            BenchmarkSplines.Report($"polygon-collider2d-outline-kernel-{samples.Length}", kernel * 1000.0, "us");
            output.Dispose();
            samples.Dispose();
        }

        [Test, Performance]
        public void ColliderChainPoseUpdate()
        {
            var spline = Spline(101);
            var boxes = User<SplineBoxColliders>(spline);
            Assert.That(boxes.ColliderCount, Is.GreaterThanOrEqualTo(1000));
            var capsules = User<SplineCapsuleColliders>(spline);
            var box = BenchmarkSplines.Median(() => boxes.RebuildImmediate());
            var capsule = BenchmarkSplines.Median(() => capsules.RebuildImmediate());
            var samples = new NativeArray<CurveSample>(boxes.SampleCount, Allocator.Persistent);
            for (var i = 0; i < samples.Length; i++)
            {
                boxes.GetSample(i, out var sample);
                samples[i] = sample;
            }
            var count = ChainPoses.Count(samples.Length, 1);
            var poses = new NativeArray<ChainPose>(count, Allocator.Persistent);
            var kernel = BenchmarkSplines.Median(() => ChainPoses.Build((CurveSample*)samples.GetUnsafePtr(), samples.Length, 1, (ChainPose*)poses.GetUnsafePtr(), count));
            BenchmarkSplines.Report($"box-collider-chain-update-{boxes.ColliderCount}", box * 1000.0, "us");
            BenchmarkSplines.Report($"capsule-collider-chain-update-{capsules.ColliderCount}", capsule * 1000.0, "us");
            BenchmarkSplines.Report($"collider-chain-pose-kernel-{count}", kernel * 1000.0, "us");
            samples.Dispose();
            poses.Dispose();
        }
    }
}
