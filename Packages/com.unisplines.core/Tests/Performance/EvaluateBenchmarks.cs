using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class EvaluateBenchmarks
    {
        static NativeSpline Create(int pointCount, SplineType type)
        {
            var spline = new NativeSpline(Allocator.Persistent) { Type = type };
            spline.SetPoints(BenchmarkSplines.Points(pointCount));
            spline.Rebuild();
            return spline;
        }

        [Test, Performance]
        public void SingleEvaluate([Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, SplineType.CatmullRom);
            var sum = float3.zero;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++)
                {
                    spline.Evaluate(i * (1.0 / BenchmarkSplines.Calls), out var sample);
                    sum += sample.Up;
                }
            });
            BenchmarkSplines.Report($"uni-evaluate-single-{pointCount}", ms * 1e6 / BenchmarkSplines.Calls, "ns/call");
            Assert.That(math.all(math.isfinite(sum)), Is.True);
        }

        [Test, Performance]
        public void SingleEvaluatePosition([Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, SplineType.CatmullRom);
            var sum = float3.zero;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.EvaluatePosition(i * (1.0 / BenchmarkSplines.Calls));
            });
            BenchmarkSplines.Report($"uni-evaluate-position-single-{pointCount}", ms * 1e6 / BenchmarkSplines.Calls, "ns/call");
            BenchmarkSplines.ReportAlloc($"uni-evaluate-position-single-{pointCount}", () => sum += spline.EvaluatePosition(0.37), 1000);
            Assert.That(math.all(math.isfinite(sum)), Is.True);
        }

        [Test, Performance]
        public unsafe void BatchEvaluate([Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, SplineType.CatmullRom);
            using var parameters = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var samples = new NativeArray<CurveSample>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var positions = new NativeArray<float3>(BenchmarkSplines.Calls, Allocator.Persistent);
            var random = new Random(7);
            var t = parameters;
            for (var i = 0; i < t.Length; i++) t[i] = random.NextDouble();
            var input = (double*)parameters.GetUnsafeReadOnlyPtr();
            var sampleOutput = (CurveSample*)samples.GetUnsafePtr();
            var positionOutput = (float3*)positions.GetUnsafePtr();
            var sampleMs = BenchmarkSplines.Median(() => spline.Evaluate(input, sampleOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-batch-{pointCount}", sampleMs * 1e6 / BenchmarkSplines.Calls, "ns/element");
            var positionMs = BenchmarkSplines.Median(() => spline.EvaluatePositions(input, positionOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-position-batch-{pointCount}", positionMs * 1e6 / BenchmarkSplines.Calls, "ns/element");
        }

        [Test, Performance]
        public void RebuildAfterMovingOnePoint([Values(100, 1000, 10000)] int pointCount, [Values] SplineType type)
        {
            MoveOnePoint(pointCount, type, 1f, "uni-rebuild-one-point");
        }

        [Test, Performance]
        public void RebuildAfterNudgingOnePoint([Values(100, 1000, 10000)] int pointCount, [Values(SplineType.CatmullRom, SplineType.Linear)] SplineType type)
        {
            MoveOnePoint(pointCount, type, 0.01f, "uni-rebuild-nudge-one-point");
        }

        static void MoveOnePoint(int pointCount, SplineType type, float offset, string name)
        {
            using var owner = Create(pointCount, type);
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
                    moved.Position = original + toggle * offset;
                    spline.SetPoint(index, moved);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"{name}-{type}-{pointCount}", ms * 1000.0 / iterations, "us");
            Assert.That(spline.Version - startVersion, Is.EqualTo(17u * iterations));
            BenchmarkSplines.ReportAlloc($"{name}-{type}-{pointCount}", () =>
            {
                toggle ^= 1;
                moved.Position = original + toggle * offset;
                spline.SetPoint(index, moved);
                spline.Rebuild();
            }, 100);
        }
    }
}
