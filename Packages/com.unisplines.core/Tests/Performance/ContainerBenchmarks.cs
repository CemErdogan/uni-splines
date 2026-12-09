using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public class ContainerBenchmarks
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            SplineSystem.ParallelRebuildCost = SplineSystem.DefaultParallelRebuildCost;
            for (var i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        SplineContainer Create(int pointCount, SplineSpace space)
        {
            var gameObject = new GameObject("Benchmark");
            _objects.Add(gameObject);
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.Space = space;
            spline.SetPoints(BenchmarkSplines.Points(pointCount), space);
            spline.RebuildImmediate();
            return spline;
        }

        [Test, Performance]
        public void SingleEvaluateWrapperOverhead()
        {
            var spline = Create(16, SplineSpace.Local);
            var native = spline.Native;
            var sum = float3.zero;
            var nativeMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += native.Evaluate(i * (1.0 / BenchmarkSplines.Calls)).Up;
            });
            var containerMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.Evaluate(i * (1.0 / BenchmarkSplines.Calls)).Up;
            });
            var nativePositionMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += native.EvaluatePosition(i * (1.0 / BenchmarkSplines.Calls));
            });
            var containerPositionMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < BenchmarkSplines.Calls; i++) sum += spline.EvaluatePosition(i * (1.0 / BenchmarkSplines.Calls));
            });
            var perCall = 1e6 / BenchmarkSplines.Calls;
            BenchmarkSplines.Report("native-evaluate-single", nativeMs * perCall, "ns/call");
            BenchmarkSplines.Report("container-evaluate-single", containerMs * perCall, "ns/call");
            BenchmarkSplines.Report("container-evaluate-overhead", (containerMs - nativeMs) * perCall, "ns/call");
            BenchmarkSplines.Report("native-evaluate-position-single", nativePositionMs * perCall, "ns/call");
            BenchmarkSplines.Report("container-evaluate-position-single", containerPositionMs * perCall, "ns/call");
            BenchmarkSplines.Report("container-evaluate-position-overhead", (containerPositionMs - nativePositionMs) * perCall, "ns/call");
            Assert.That(math.all(math.isfinite(sum)), Is.True);
        }

        [Test, Performance]
        public void SystemStepWithCleanContainers([Values] SplineSpace space)
        {
            for (var i = 0; i < 1000; i++) Create(8, space);
            SplineSystem.Step(UpdateMode.Update);
            var visits = SplineSystem.VisitCount;
            const int steps = 100;
            var ms = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < steps; i++) SplineSystem.Step(UpdateMode.Update);
            });
            var visitsPerStep = (SplineSystem.VisitCount - visits) / (17 * steps);
            BenchmarkSplines.Report($"system-step-1000-clean-{space.ToString().ToLowerInvariant()}", ms * 1000.0 / steps, "us/step");
            BenchmarkSplines.Report($"system-step-1000-clean-{space.ToString().ToLowerInvariant()}-visits", visitsPerStep, "containers/step");
            if (space == SplineSpace.World) Assert.That(visitsPerStep, Is.EqualTo(0));
        }

        [Test, Performance]
        public void SystemStepWithDirtyContainers([Values(2, 8, 100)] int count, [Values(5, 20, 100, 500)] int pointCount, [Values] bool movesEveryPoint)
        {
            var splines = new SplineContainer[count];
            for (var i = 0; i < splines.Length; i++) splines[i] = Create(pointCount, SplineSpace.Local);
            var points = BenchmarkSplines.Points(pointCount);
            var toggle = 0;
            void Dirty()
            {
                toggle ^= 1;
                for (var i = 0; i < splines.Length; i++)
                {
                    if (movesEveryPoint)
                    {
                        points[0].Position.y = toggle;
                        splines[i].SetPoints(points, SplineSpace.Local);
                    }
                    else
                    {
                        splines[i].SetPointPosition(pointCount / 2, new float3(toggle, 1f, 2f), SplineSpace.Local);
                    }
                }
            }
            var kind = movesEveryPoint ? "full" : "one-point";
            SplineSystem.ParallelRebuildCost = int.MaxValue;
            var direct = MedianStep(Dirty);
            SplineSystem.ParallelRebuildCost = 0;
            var parallelBefore = SplineSystem.ParallelRebuildCount;
            var jobs = MedianStep(Dirty);
            Assert.That(SplineSystem.ParallelRebuildCount, Is.GreaterThan(parallelBefore));
            BenchmarkSplines.Report($"system-step-{count}-dirty-{pointCount}-points-{kind}-direct", direct, "us/step");
            BenchmarkSplines.Report($"system-step-{count}-dirty-{pointCount}-points-{kind}-jobs", jobs, "us/step");
        }

        static double MedianStep(System.Action dirty)
        {
            var times = new double[15];
            for (var i = -3; i < times.Length; i++)
            {
                dirty();
                var start = Stopwatch.GetTimestamp();
                SplineSystem.Step(UpdateMode.Update);
                var elapsed = (Stopwatch.GetTimestamp() - start) * 1e6 / Stopwatch.Frequency;
                if (i >= 0) times[i] = elapsed;
            }
            System.Array.Sort(times);
            return times[times.Length / 2];
        }
    }
}
