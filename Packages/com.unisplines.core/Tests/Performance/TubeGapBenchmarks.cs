using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public class TubeGapBenchmarks
    {
        const int SampleRate = 10;
        const int Samples = 10000;
        const int Sides = 16;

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

        SplineTube CreateTube(SplineContainer spline, bool multithreaded)
        {
            var gameObject = new GameObject("Tube");
            _objects.Add(gameObject);
            var tube = gameObject.AddComponent<SplineTube>();
            tube.Spline = spline;
            tube.Size = 0.3f;
            tube.Sides = Sides;
            tube.CapMode = TubeCapMode.Flat;
            tube.Multithreaded = multithreaded;
            tube.RebuildImmediate();
            return tube;
        }

        [Test, Performance]
        public void GapAgainstTwoClippedTubes([Values] bool multithreaded)
        {
            var gameObject = new GameObject("Spline");
            _objects.Add(gameObject);
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.SampleRate = SampleRate;
            spline.SetPoints(BenchmarkSplines.Points(Samples / SampleRate + 1), SplineSpace.Local);
            spline.RebuildImmediate();
            var mode = multithreaded ? "parallel" : "single";
            var gapped = CreateTube(spline, multithreaded);
            var step = 0;
            System.Action tween = () =>
            {
                var half = 0.02 + 0.0001 * (step++ % 100);
                gapped.SetGap(0.5 - half, 0.5 + half);
                gapped.RebuildImmediate();
            };
            BenchmarkSplines.Report($"tube-gap-{Samples}x{Sides}-{mode}-rebuild", BenchmarkSplines.Median(tween), "ms");
            BenchmarkSplines.ReportAlloc($"tube-gap-{Samples}x{Sides}-{mode}-rebuild", tween, 3);
            var first = CreateTube(spline, multithreaded);
            var second = CreateTube(spline, multithreaded);
            step = 0;
            System.Action clips = () =>
            {
                var half = 0.02 + 0.0001 * (step++ % 100);
                first.SetClipRange(0.0, 0.5 - half);
                second.SetClipRange(0.5 + half, 1.0);
                first.RebuildImmediate();
                second.RebuildImmediate();
            };
            BenchmarkSplines.Report($"tube-two-clips-{Samples}x{Sides}-{mode}-rebuild", BenchmarkSplines.Median(clips), "ms");
            gapped.SetGap(0.45, 0.55);
            first.SetClipRange(0.0, 0.45);
            second.SetClipRange(0.55, 1.0);
            gapped.RebuildImmediate();
            first.RebuildImmediate();
            second.RebuildImmediate();
            Debug.Log($"[perf] tube-gap-{mode}-size {gapped.VertexCount} vertices against {first.VertexCount + second.VertexCount} in two tubes");
            Assert.That(math.abs(gapped.VertexCount - first.VertexCount - second.VertexCount), Is.LessThanOrEqualTo(2 * (Sides + 1)));
        }
    }
}
