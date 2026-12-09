using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class FrameBenchmarks
    {
        static NativeSpline Create(int pointCount, FrameMode mode)
        {
            var points = BenchmarkSplines.Points(pointCount);
            for (var i = 0; i < points.Length; i++) points[i].Normal = math.normalize(new float3(math.sin(i * 0.3f), 1f, math.cos(i * 0.5f)));
            var spline = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom, FrameMode = mode };
            spline.SetPoints(points);
            spline.Rebuild();
            return spline;
        }

        static string Name(FrameMode mode)
        {
            return mode == FrameMode.MinimalTwist ? "minimal-twist" : "interpolated";
        }

        [Test, Performance]
        public void SingleEvaluate([Values] FrameMode mode, [Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, mode);
            var sum = float3.zero;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++)
                {
                    spline.Evaluate(i * (1.0 / BenchmarkSplines.Calls), out var sample);
                    sum += sample.Up;
                }
            });
            BenchmarkSplines.Report($"frame-evaluate-single-{Name(mode)}-{pointCount}", ms * 1e6 / BenchmarkSplines.Calls, "ns/call");
            Assert.That(math.all(math.isfinite(sum)), Is.True);
        }

        [Test, Performance]
        public unsafe void BatchEvaluate([Values] FrameMode mode, [Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, mode);
            using var parameters = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var samples = new NativeArray<CurveSample>(BenchmarkSplines.Calls, Allocator.Persistent);
            var random = new Random(7);
            var t = parameters;
            for (var i = 0; i < t.Length; i++) t[i] = random.NextDouble();
            var input = (double*)parameters.GetUnsafeReadOnlyPtr();
            var output = (CurveSample*)samples.GetUnsafePtr();
            var ms = BenchmarkSplines.Median(() => spline.Evaluate(input, output, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"frame-evaluate-batch-{Name(mode)}-{pointCount}", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
        }

        [Test, Performance]
        public void RebuildAfterMovingOnePoint([Values] FrameMode mode, [Values(100, 1000, 10000)] int pointCount)
        {
            using var owner = Create(pointCount, mode);
            var spline = owner;
            spline.BakeSamples = false;
            spline.Rebuild();
            const int iterations = 1000;
            var index = pointCount / 2;
            var moved = spline.Points[index];
            var original = moved.Position;
            var toggle = 0;
            var startVersion = spline.Version;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    toggle ^= 1;
                    moved.Position = original + toggle;
                    spline.SetPoint(index, moved);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"frame-rebuild-one-point-{Name(mode)}-{pointCount}", ms * 1000.0 / iterations, "us");
            Assert.That(spline.Version - startVersion, Is.EqualTo(17u * iterations));
        }

        [Test, Performance]
        public void FullRebuild([Values] FrameMode mode)
        {
            const int pointCount = 1000;
            using var owner = Create(pointCount, mode);
            var spline = owner;
            var points = BenchmarkSplines.Points(pointCount);
            const int iterations = 20;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    spline.SetPoints(points);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"frame-rebuild-full-{Name(mode)}-{pointCount}-with-samples", ms * 1000.0 / iterations, "us");
        }
    }
}
