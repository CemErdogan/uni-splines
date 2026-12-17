using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public class RopeRebuildBenchmarks
    {
        const int RopeCount = 20;
        const int PointCount = 40;

        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            SplineSystem.ParallelRebuildCost = SplineSystem.DefaultParallelRebuildCost;
            for (var i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        static void RopePoints(ControlPoint[] points, int rope, int frame)
        {
            var phase = frame * 0.37f + rope * 1.3f;
            for (var i = 0; i < points.Length; i++)
            {
                var x = i * 0.25f;
                var sag = 0.6f * math.sin(math.PI * i / (points.Length - 1));
                var sway = 0.15f * math.sin(phase + i * 0.4f);
                points[i] = new ControlPoint(new float3(x, -sag + 0.05f * math.cos(phase * 1.7f + i), sway + rope));
            }
        }

        SplineContainer[] CreateRopes(int sampleRate, SampleMode mode, bool tube)
        {
            var ropes = new SplineContainer[RopeCount];
            var points = new ControlPoint[PointCount];
            for (var r = 0; r < RopeCount; r++)
            {
                var gameObject = new GameObject("Rope");
                _objects.Add(gameObject);
                var rope = gameObject.AddComponent<SplineContainer>();
                rope.Space = SplineSpace.World;
                rope.Type = SplineType.CatmullRom;
                rope.SampleRate = sampleRate;
                rope.SampleMode = mode;
                RopePoints(points, r, 0);
                rope.SetPoints(points);
                if (tube) gameObject.AddComponent<SplineTube>().Spline = rope;
                rope.RebuildImmediate();
                ropes[r] = rope;
            }
            return ropes;
        }

        static string Name(SampleMode mode)
        {
            return mode == SampleMode.Uniform ? "uniform" : "parametric";
        }

        [Test, Performance]
        public void RopeRebuild([Values(10, 4, 2, 1)] int sampleRate, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode, [Values] bool tube)
        {
            var ropes = CreateRopes(sampleRate, mode, tube);
            var points = new ControlPoint[PointCount];
            var frame = 0;
            void Move()
            {
                frame++;
                for (var r = 0; r < RopeCount; r++)
                {
                    RopePoints(points, r, frame);
                    ropes[r].SetPoints(points);
                }
            }
            var direct = MedianMicroseconds(Move, () =>
            {
                for (var r = 0; r < RopeCount; r++) ropes[r].RebuildImmediate();
            });
            SplineSystem.ParallelRebuildCost = int.MaxValue;
            var serialStep = MedianMicroseconds(Move, () => SplineSystem.Step(UpdateMode.Update));
            SplineSystem.ParallelRebuildCost = 0;
            var jobStep = MedianMicroseconds(Move, () => SplineSystem.Step(UpdateMode.Update));
            var name = $"rope-rebuild-{RopeCount}x{PointCount}-rate-{sampleRate}-{Name(mode)}{(tube ? "-tube" : "")}";
            BenchmarkSplines.Report($"{name}-direct", direct, "us/20-ropes");
            BenchmarkSplines.Report($"{name}-system-serial", serialStep, "us/20-ropes");
            BenchmarkSplines.Report($"{name}-system-jobs", jobStep, "us/20-ropes");
        }

        [Test, Performance]
        public void RopeRebuildWithoutSamples([Values] bool inverseCells)
        {
            var splines = new NativeSpline[RopeCount];
            var points = new ControlPoint[PointCount];
            try
            {
                for (var r = 0; r < RopeCount; r++)
                {
                    splines[r] = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom, BakeSamples = false, InverseCells = inverseCells };
                    RopePoints(points, r, 0);
                    splines[r].SetPoints(points);
                    splines[r].Rebuild();
                }
                var frame = 0;
                var us = MedianMicroseconds(() =>
                {
                    frame++;
                    for (var r = 0; r < RopeCount; r++)
                    {
                        RopePoints(points, r, frame);
                        splines[r].SetPoints(points);
                    }
                }, () =>
                {
                    for (var r = 0; r < RopeCount; r++) splines[r].Rebuild();
                });
                BenchmarkSplines.Report($"rope-rebuild-{RopeCount}x{PointCount}-no-samples-native{(inverseCells ? "" : "-no-cells")}", us, "us/20-ropes");
            }
            finally
            {
                for (var r = 0; r < RopeCount; r++)
                {
                    if (splines[r].IsCreated) splines[r].Dispose();
                }
            }
        }

        [Test, Performance]
        public void DistanceQueriesWithoutCells([Values] bool inverseCells)
        {
            var points = new ControlPoint[PointCount];
            RopePoints(points, 0, 0);
            using var owner = new NativeSpline(Allocator.Persistent) { Type = SplineType.CatmullRom, BakeSamples = false, InverseCells = inverseCells };
            var spline = owner;
            spline.SetPoints(points);
            spline.Rebuild();
            const int calls = 20000;
            var length = spline.Length;
            var sum = 0.0;
            var percentMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < calls; i++) sum += spline.GetPercent(length * (i + 0.5) / calls);
            });
            var distanceMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < calls; i++) sum += spline.GetDistance((i + 0.5) / calls);
            });
            var name = inverseCells ? "cells" : "no-cells";
            BenchmarkSplines.Report($"rope-get-percent-single-{name}", percentMs * 1e6 / calls, "ns/call");
            BenchmarkSplines.Report($"rope-get-distance-single-{name}", distanceMs * 1e6 / calls, "ns/call");
            Assert.That(math.isfinite(sum), Is.True);
        }

        static double MedianMicroseconds(System.Action prepare, System.Action measured)
        {
            var times = new double[31];
            for (var i = -5; i < times.Length; i++)
            {
                prepare();
                var start = Stopwatch.GetTimestamp();
                measured();
                var elapsed = (Stopwatch.GetTimestamp() - start) * 1e6 / Stopwatch.Frequency;
                if (i >= 0) times[i] = elapsed;
            }
            System.Array.Sort(times);
            return times[times.Length / 2];
        }
    }
}
