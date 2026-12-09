using NUnit.Framework;
using Unity.Collections;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class PointEditingBenchmarks
    {
        [Test, Performance]
        public void AppendAndRemoveFirst([Values(100, 1000)] int pointCount, [Values(false, true)] bool bake)
        {
            using var owner = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom, BakeSamples = bake };
            var spline = owner;
            spline.SetPoints(BenchmarkSplines.Points(pointCount));
            spline.Rebuild();
            const int iterations = 1000;
            var next = pointCount;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    spline.InsertPoint(spline.PointCount, new ControlPoint(BenchmarkSplines.PointPosition(next++)));
                    spline.RemovePoint(0);
                    spline.Rebuild();
                }
            });
            var suffix = bake ? "samples" : "no-samples";
            BenchmarkSplines.Report($"uni-append-remove-first-{suffix}-{pointCount}", ms * 1000.0 / iterations, "us");
            var moved = spline.Points[pointCount / 2];
            var original = moved.Position;
            var toggle = 0;
            ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    toggle ^= 1;
                    moved.Position = original + toggle * 0.01f;
                    spline.SetPoint(pointCount / 2, moved);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"uni-move-middle-point-{suffix}-{pointCount}", ms * 1000.0 / iterations, "us");
            ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < iterations; i++)
                {
                    toggle ^= 1;
                    var first = spline.Points[0];
                    first.Position += toggle * 0.01f;
                    spline.SetPoint(0, first);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"uni-move-first-point-{suffix}-{pointCount}", ms * 1000.0 / iterations, "us");
            var points = spline.Points.ToArray();
            ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < 20; i++)
                {
                    System.Array.Copy(points, 1, points, 0, points.Length - 1);
                    points[points.Length - 1] = new ControlPoint(BenchmarkSplines.PointPosition(next++));
                    spline.SetPoints(points);
                    spline.Rebuild();
                }
            });
            BenchmarkSplines.Report($"uni-set-points-shifted-{suffix}-{pointCount}", ms * 1000.0 / 20, "us");
            Assert.That(spline.PointCount, Is.EqualTo(pointCount));
        }
    }
}
