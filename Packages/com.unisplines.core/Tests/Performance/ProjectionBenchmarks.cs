using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class ProjectionBenchmarks
    {
        const int Queries = 1000;

        static NativeArray<float3> RandomQueries(int pointCount, uint seed)
        {
            var random = new Random(seed);
            var queries = new NativeArray<float3>(Queries, Allocator.Persistent);
            for (var i = 0; i < Queries; i++) queries[i] = new float3(random.NextFloat(-2f, pointCount + 1f), random.NextFloat(-6f, 6f), random.NextFloat(-5f, 5f));
            return queries;
        }

        static NativeArray<float3> MovingQueries(int pointCount)
        {
            var queries = new NativeArray<float3>(Queries, Allocator.Persistent);
            for (var i = 0; i < Queries; i++)
            {
                var x = (pointCount - 1f) * i / (Queries - 1f);
                queries[i] = BenchmarkSplines.PointPosition(0) + new float3(x, 3f * math.sin(x * 0.7f) + 1.5f * math.sin(i * 0.05f), 2f * math.cos(x * 0.4f) + math.cos(i * 0.03f));
            }
            return queries;
        }

        [Test, Performance]
        public unsafe void Exact([Values(16, 100, 1000, 10000)] int pointCount)
        {
            using var spline = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom };
            spline.SetPoints(BenchmarkSplines.Points(pointCount));
            spline.Rebuild();
            using var queries = RandomQueries(pointCount, 5);
            using var moving = MovingQueries(pointCount);
            using var results = new NativeArray<NearestPoint>(Queries, Allocator.Persistent);
            var input = (float3*)queries.GetUnsafeReadOnlyPtr();
            var output = (NearestPoint*)results.GetUnsafePtr();
            var sum = 0.0;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < Queries; i++) sum += spline.Project(input[i]);
            });
            BenchmarkSplines.Report($"uni-project-exact-single-{pointCount}", ms * 1e6 / Queries, "ns/query");
            BenchmarkSplines.ReportAlloc($"uni-project-exact-single-{pointCount}", () => sum += spline.Project(input[7]), 1000);
            ms = BenchmarkSplines.Median(() => spline.Project(input, output, Queries));
            BenchmarkSplines.Report($"uni-project-exact-batch-{pointCount}", ms * 1e6 / Queries, "ns/query");
            var path = (float3*)moving.GetUnsafeReadOnlyPtr();
            ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < Queries; i++) sum += spline.Project(path[i]);
            });
            BenchmarkSplines.Report($"uni-project-exact-path-cold-{pointCount}", ms * 1e6 / Queries, "ns/query");
            ms = BenchmarkSplines.Median(() =>
            {
                var hint = 0.0;
                for (var i = 0; i < Queries; i++) hint = spline.ProjectNear(path[i], hint);
                sum += hint;
            });
            BenchmarkSplines.Report($"uni-project-exact-path-warm-{pointCount}", ms * 1e6 / Queries, "ns/query");
            Assert.That(math.isfinite(sum), Is.True);
        }

        [Test, Performance]
        public unsafe void Cached([Values(16, 100, 1000)] int pointCount)
        {
            using var spline = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom };
            spline.SetPoints(BenchmarkSplines.Points(pointCount));
            spline.Rebuild();
            using var queries = RandomQueries(pointCount, 5);
            using var results = new NativeArray<NearestPoint>(Queries, Allocator.Persistent);
            var input = (float3*)queries.GetUnsafeReadOnlyPtr();
            var output = (NearestPoint*)results.GetUnsafePtr();
            var sum = 0.0;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < Queries; i++) sum += spline.ProjectCached(input[i]);
            });
            BenchmarkSplines.Report($"uni-project-cached-single-rate10-{pointCount}", ms * 1e6 / Queries, "ns/query");
            ms = BenchmarkSplines.Median(() => spline.ProjectCached(input, output, Queries));
            BenchmarkSplines.Report($"uni-project-cached-batch-rate10-{pointCount}", ms * 1e6 / Queries, "ns/query");
            var maxError = 0f;
            for (var i = 0; i < Queries; i++) maxError = math.max(maxError, math.abs(results[i].Distance - spline.ProjectPoint(input[i]).Distance));
            BenchmarkSplines.Report($"uni-project-cached-max-distance-error-rate10-{pointCount}", maxError * 1000.0, "milli-units");
            Assert.That(math.isfinite(sum), Is.True);
        }
    }
}
