using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class ArcTableBenchmarks
    {
        const int PointCount = 1000;

        static ControlPoint[] WildBezierPoints()
        {
            var random = new Random(41);
            var points = new ControlPoint[PointCount];
            for (var i = 0; i < PointCount; i++)
            {
                points[i] = new ControlPoint(random.NextFloat3(-10f, 10f)) { Mode = TangentMode.Broken };
                points[i].TangentIn = random.NextFloat3(-6f, 6f);
                points[i].TangentOut = random.NextFloat3(-6f, 6f);
            }
            return points;
        }

        [Test, Performance]
        public void FullRebuildPerSegment([Values(SplineType.CatmullRom, SplineType.Bezier, SplineType.Linear)] SplineType type)
        {
            var points = type == SplineType.Bezier ? WildBezierPoints() : BenchmarkSplines.Points(PointCount);
            using var owner = new NativeSpline(Allocator.Persistent) { Type = type, BakeSamples = false };
            var spline = owner;
            spline.SetPoints(points);
            spline.Rebuild();
            const int iterations = 20;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    spline.SetPoints(points);
                    spline.Rebuild();
                }
            });
            var name = type == SplineType.Bezier ? "wild-bezier" : type == SplineType.Linear ? "linear" : "catmull-rom";
            BenchmarkSplines.Report($"uni-full-rebuild-per-segment-{name}-{PointCount}", ms * 1e6 / iterations / spline.SegmentCount, "ns/segment");
            var solveCells = 0;
            for (var s = 0; s < spline.SegmentCount; s++) solveCells += math.countbits(spline.Arcs[s].SolveCells);
            BenchmarkSplines.Report($"uni-solve-cells-{name}-{PointCount}", 100.0 * solveCells / (spline.SegmentCount * SegmentArc.CellCount), "percent");
        }
    }
}
