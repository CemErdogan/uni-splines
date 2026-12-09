using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class DistanceBenchmarks
    {
        static NativeSpline Create(int pointCount, SampleMode mode)
        {
            var spline = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom, SampleMode = mode };
            spline.SetPoints(BenchmarkSplines.Points(pointCount));
            spline.Rebuild();
            return spline;
        }

        [Test, Performance]
        public void SingleDistanceQueries([Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, SampleMode.Parametric);
            var length = spline.Length;
            var sum = 0.0;
            var solveCells = 0;
            for (var s = 0; s < spline.SegmentCount; s++) solveCells += math.countbits(spline.Arcs[s].SolveCells);
            BenchmarkSplines.Report($"uni-solve-cells-{pointCount}", 100.0 * solveCells / (spline.SegmentCount * SegmentArc.CellCount), "percent");
            var travelMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.Travel(i * (1.0 / BenchmarkSplines.Calls), 0.01f * length);
            });
            BenchmarkSplines.Report($"uni-travel-single-{pointCount}", travelMs * 1e6 / BenchmarkSplines.Calls, "ns/call");
            var percentMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.GetPercent(i * (double)length / BenchmarkSplines.Calls);
            });
            BenchmarkSplines.Report($"uni-get-percent-single-{pointCount}", percentMs * 1e6 / BenchmarkSplines.Calls, "ns/call");
            var distanceMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.GetDistance(i * (1.0 / BenchmarkSplines.Calls));
            });
            BenchmarkSplines.Report($"uni-get-distance-single-{pointCount}", distanceMs * 1e6 / BenchmarkSplines.Calls, "ns/call");
            Assert.That(math.isfinite(sum), Is.True);
        }

        [Test, Performance]
        public unsafe void ZeroTangentBezierBatch()
        {
            using var spline = new NativeSpline(Allocator.Persistent) { Type = SplineType.Bezier, SampleMode = SampleMode.Uniform };
            spline.SetPoints(BenchmarkSplines.Points(1000));
            spline.Rebuild();
            using var parameters = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var positions = new NativeArray<float3>(BenchmarkSplines.Calls, Allocator.Persistent);
            var random = new Random(11);
            var values = parameters;
            for (var i = 0; i < values.Length; i++) values[i] = random.NextDouble();
            var input = (double*)parameters.GetUnsafeReadOnlyPtr();
            var output = (float3*)positions.GetUnsafePtr();
            var solveCells = 0;
            for (var s = 0; s < spline.SegmentCount; s++) solveCells += math.countbits(spline.Arcs[s].SolveCells);
            BenchmarkSplines.Report("uni-solve-cells-zero-tangent-bezier-1000", 100.0 * solveCells / (spline.SegmentCount * SegmentArc.CellCount), "percent");
            var ms = BenchmarkSplines.Median(() => spline.EvaluatePositions(input, output, BenchmarkSplines.Calls));
            BenchmarkSplines.Report("uni-uniform-evaluate-position-batch-zero-tangent-bezier-1000", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
        }

        [Test, Performance]
        public void UniformEvaluateSingle([Values(16, 1000)] int pointCount)
        {
            using var spline = Create(pointCount, SampleMode.Uniform);
            var sum = float3.zero;
            var sampleMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++)
                {
                    spline.Evaluate(i * (1.0 / BenchmarkSplines.Calls), out var sample);
                    sum += sample.Up;
                }
            });
            BenchmarkSplines.Report($"uni-uniform-evaluate-single-{pointCount}", sampleMs * 1e6 / BenchmarkSplines.Calls, "ns/call");
            var positionMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.EvaluatePosition(i * (1.0 / BenchmarkSplines.Calls));
            });
            BenchmarkSplines.Report($"uni-uniform-evaluate-position-single-{pointCount}", positionMs * 1e6 / BenchmarkSplines.Calls, "ns/call");
            Assert.That(math.all(math.isfinite(sum)), Is.True);
        }

        [Test, Performance]
        public unsafe void DistanceBatches([Values(16, 1000)] int pointCount, [Values(false, true)] bool refine)
        {
            using var parametric = Create(pointCount, SampleMode.Parametric);
            var spline = parametric;
            spline.RefineArcLength = refine;
            using var uniform = Create(pointCount, SampleMode.Uniform);
            var uniformSpline = uniform;
            uniformSpline.RefineArcLength = refine;
            using var inputs = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var percents = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var samples = new NativeArray<CurveSample>(BenchmarkSplines.Calls, Allocator.Persistent);
            using var positions = new NativeArray<float3>(BenchmarkSplines.Calls, Allocator.Persistent);
            var random = new Random(9);
            var values = inputs;
            for (var i = 0; i < values.Length; i++) values[i] = random.NextDouble();
            var unit = (double*)inputs.GetUnsafeReadOnlyPtr();
            var distanceArray = new NativeArray<double>(BenchmarkSplines.Calls, Allocator.Persistent);
            for (var i = 0; i < values.Length; i++) distanceArray[i] = values[i] * spline.Length;
            var distances = (double*)distanceArray.GetUnsafeReadOnlyPtr();
            var percentOutput = (double*)percents.GetUnsafePtr();
            var sampleOutput = (CurveSample*)samples.GetUnsafePtr();
            var positionOutput = (float3*)positions.GetUnsafePtr();
            var suffix = refine ? $"{pointCount}-refined" : $"{pointCount}";
            var ms = BenchmarkSplines.Median(() => spline.GetPercents(distances, percentOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-get-percents-batch-{suffix}", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
            ms = BenchmarkSplines.Median(() => spline.EvaluateAtDistance(distances, sampleOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-at-distance-batch-{suffix}", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
            ms = BenchmarkSplines.Median(() => spline.EvaluatePositionsAtDistance(distances, positionOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-evaluate-position-at-distance-batch-{suffix}", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
            ms = BenchmarkSplines.Median(() => uniform.Evaluate(unit, sampleOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-uniform-evaluate-batch-{suffix}", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
            ms = BenchmarkSplines.Median(() => uniform.EvaluatePositions(unit, positionOutput, BenchmarkSplines.Calls));
            BenchmarkSplines.Report($"uni-uniform-evaluate-position-batch-{suffix}", ms * 1e6 / BenchmarkSplines.Calls, "ns/element");
            distanceArray.Dispose();
        }
    }
}
