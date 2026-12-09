using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class SampleBenchmarks
    {
        static NativeSpline Create(int pointCount, SampleMode mode)
        {
            var spline = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom, SampleMode = mode, SampleRate = 10 };
            spline.SetPoints(BenchmarkSplines.Points(pointCount));
            spline.Rebuild();
            return spline;
        }

        [Test, Performance]
        public void RebuildAfterMovingOnePointWithSamples([Values(100, 1000, 10000)] int pointCount, [Values] SampleMode mode)
        {
            using var owner = Create(pointCount, mode);
            var spline = owner;
            var iterations = mode == SampleMode.Uniform ? 20 : 1000;
            var index = pointCount / 2;
            var moved = spline.Points[index];
            var original = moved.Position;
            var toggle = 0;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    toggle ^= 1;
                    moved.Position = original + toggle * 0.01f;
                    spline.SetPoint(index, moved);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"uni-rebuild-one-point-samples-{mode}-{pointCount}", ms * 1000.0 / iterations, "us");
            Assert.That(spline.SampleCount, Is.GreaterThan(0));
        }

        [Test, Performance]
        public void FullRebuild([Values] SampleMode mode, [Values(false, true)] bool bake)
        {
            using var owner = Create(1000, mode);
            var spline = owner;
            spline.BakeSamples = bake;
            spline.Rebuild();
            var points = BenchmarkSplines.Points(1000);
            const int iterations = 20;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    spline.SetPoints(points);
                    spline.Rebuild();
                }
            });
            var name = bake ? $"uni-full-rebuild-samples-{mode}-1000" : $"uni-full-rebuild-no-samples-{mode}-1000";
            BenchmarkSplines.Report(name, ms * 1000.0 / iterations, "us");
            if (bake) BenchmarkSplines.Report($"uni-full-rebuild-per-sample-{mode}-1000", ms * 1e6 / iterations / spline.SampleCount, "ns/sample");
        }

        [Test, Performance]
        public void RebakeSamplesOnly([Values] SampleMode mode)
        {
            using var owner = Create(1000, mode);
            var spline = owner;
            const int iterations = 20;
            var toggle = 0;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    toggle ^= 1;
                    spline.SampleRate = 10 + toggle;
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"uni-rebake-samples-per-sample-{mode}-1000", ms * 1e6 / iterations / spline.SampleCount, "ns/sample");
        }

        [Test, Performance]
        public void RigidTransformRebuild([Values(100, 1000, 10000)] int pointCount)
        {
            using var owner = Create(pointCount, SampleMode.Parametric);
            var spline = owner;
            var scale = new float3(2f, 1f, 0.5f);
            var first = float4x4.TRS(new float3(1f, 2f, 3f), quaternion.Euler(0.1f, 0.2f, 0.3f), scale);
            var second = float4x4.TRS(new float3(-1f, 0f, 4f), quaternion.Euler(0.4f, -0.2f, 1.3f), scale);
            spline.SetTransform(first);
            spline.Rebuild();
            const int iterations = 100;
            var toggle = 0;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    toggle ^= 1;
                    spline.SetTransform(toggle == 0 ? first : second);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"uni-rigid-transform-rebuild-{pointCount}", ms * 1000.0 / iterations, "us");
            BenchmarkSplines.Report($"uni-rigid-transform-per-sample-{pointCount}", ms * 1e6 / iterations / spline.SampleCount, "ns/sample");
        }

        [Test, Performance]
        public unsafe void EvaluateCachedAgainstExact([Values] SampleMode mode)
        {
            using var spline = Create(1000, mode);
            using var parameters = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var samples = new NativeArray<CurveSample>(BenchmarkSplines.Calls, Allocator.Persistent);
            var random = new Random(13);
            var values = parameters;
            for (var i = 0; i < values.Length; i++) values[i] = random.NextDouble();
            var input = (double*)parameters.GetUnsafeReadOnlyPtr();
            var output = (CurveSample*)samples.GetUnsafePtr();
            var sum = float3.zero;
            var cachedSingle = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++)
                {
                    spline.EvaluateCached(i * (1.0 / BenchmarkSplines.Calls), out var sample);
                    sum += sample.Up;
                }
            });
            BenchmarkSplines.Report($"uni-evaluate-cached-single-{mode}-1000", cachedSingle * 1e6 / BenchmarkSplines.Calls, "ns/call");
            var exactSingle = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++)
                {
                    spline.Evaluate(i * (1.0 / BenchmarkSplines.Calls), out var sample);
                    sum += sample.Up;
                }
            });
            BenchmarkSplines.Report($"uni-evaluate-exact-single-{mode}-1000", exactSingle * 1e6 / BenchmarkSplines.Calls, "ns/call");
            var cachedBatch = BenchmarkSplines.Median(() => spline.EvaluateCached(input, output, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-cached-batch-{mode}-1000", cachedBatch * 1e6 / BenchmarkSplines.Calls, "ns/element");
            var exactBatch = BenchmarkSplines.Median(() => spline.Evaluate(input, output, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-exact-batch-{mode}-1000", exactBatch * 1e6 / BenchmarkSplines.Calls, "ns/element");
            var uniformBatch = BenchmarkSplines.Median(() => spline.EvaluateUniform(0.0, 1.0, output, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-uniform-range-batch-{mode}-1000", uniformBatch * 1e6 / BenchmarkSplines.Calls, "ns/element");
            Assert.That(math.all(math.isfinite(sum)), Is.True);
        }
    }
}
