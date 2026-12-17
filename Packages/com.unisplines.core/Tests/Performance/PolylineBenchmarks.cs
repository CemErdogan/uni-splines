using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public class PolylineBenchmarks
    {
        const int Ropes = 20;
        const int Vertices = 40;
        const int Frames = 20;

        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        SplineContainer[] CreateRopes()
        {
            var splines = new SplineContainer[Ropes];
            for (var i = 0; i < Ropes; i++)
            {
                var gameObject = new GameObject("Rope");
                _objects.Add(gameObject);
                splines[i] = gameObject.AddComponent<SplineContainer>();
                splines[i].Space = SplineSpace.World;
            }
            return splines;
        }

        static float3[][] Polylines(float phase)
        {
            var polylines = new float3[Ropes][];
            for (var r = 0; r < Ropes; r++)
            {
                var rope = new float3[Vertices];
                for (var i = 0; i < Vertices; i++)
                {
                    var x = i * 0.25f + 0.08f * math.sin(i * 2.3f + r);
                    rope[i] = new float3(x, math.sin(x * 0.5f + phase + r) * 1.5f, r + math.cos(x * 0.3f + phase) * 0.4f);
                }
                polylines[r] = rope;
            }
            return polylines;
        }

        static ControlPoint[][] Points(float3[][] polylines)
        {
            var result = new ControlPoint[polylines.Length][];
            for (var r = 0; r < polylines.Length; r++)
            {
                result[r] = new ControlPoint[polylines[r].Length];
                for (var i = 0; i < polylines[r].Length; i++) result[r][i] = new ControlPoint(polylines[r][i]);
            }
            return result;
        }

        [Test, Performance]
        public void TwentyRopesPerFrame()
        {
            var splines = CreateRopes();
            var a = Polylines(0f);
            var b = Polylines(0.2f);
            var pointsA = Points(a);
            var pointsB = Points(b);
            var fit = new PolylineFit
            {
                Spacing = 0.25f,
                SmoothPasses = 2,
                Smoothing = 0.5f,
                PinnedEnds = 1,
                StartUp = new float3(0f, 1f, 0f)
            };
            var skipFit = fit;
            skipFit.Tolerance = 0.01f;

            var fitMs = BenchmarkSplines.Median(() =>
            {
                for (var f = 0; f < Frames; f++)
                {
                    var input = (f & 1) == 0 ? a : b;
                    for (var r = 0; r < Ropes; r++) splines[r].SetPolyline(input[r], fit);
                }
            });
            var fitRebuildMs = BenchmarkSplines.Median(() =>
            {
                for (var f = 0; f < Frames; f++)
                {
                    var input = (f & 1) == 0 ? a : b;
                    for (var r = 0; r < Ropes; r++) splines[r].SetPolyline(input[r], fit);
                    SplineSystem.Step(UpdateMode.Update);
                }
            });
            var setPointsMs = BenchmarkSplines.Median(() =>
            {
                for (var f = 0; f < Frames; f++)
                {
                    var input = (f & 1) == 0 ? pointsA : pointsB;
                    for (var r = 0; r < Ropes; r++) splines[r].SetPoints(input[r]);
                }
            });
            var setPointsRebuildMs = BenchmarkSplines.Median(() =>
            {
                for (var f = 0; f < Frames; f++)
                {
                    var input = (f & 1) == 0 ? pointsA : pointsB;
                    for (var r = 0; r < Ropes; r++) splines[r].SetPoints(input[r]);
                    SplineSystem.Step(UpdateMode.Update);
                }
            });
            for (var r = 0; r < Ropes; r++) splines[r].SetPolyline(a[r], skipFit);
            SplineSystem.Step(UpdateMode.Update);
            var skipMs = BenchmarkSplines.Median(() =>
            {
                for (var f = 0; f < Frames; f++)
                {
                    for (var r = 0; r < Ropes; r++) splines[r].SetPolyline(a[r], skipFit);
                    SplineSystem.Step(UpdateMode.Update);
                }
            });
            var perFrame = 1000.0 / Frames;
            BenchmarkSplines.Report("polyline-20x40-setpolyline", fitMs * perFrame, "us/frame");
            BenchmarkSplines.Report("polyline-20x40-setpolyline-rebuild", fitRebuildMs * perFrame, "us/frame");
            BenchmarkSplines.Report("polyline-20x40-setpoints", setPointsMs * perFrame, "us/frame");
            BenchmarkSplines.Report("polyline-20x40-setpoints-rebuild", setPointsRebuildMs * perFrame, "us/frame");
            BenchmarkSplines.Report("polyline-20x40-setpolyline-skipped-rebuild", skipMs * perFrame, "us/frame");
            BenchmarkSplines.Report("polyline-20x40-points-per-rope", splines[0].PointCount, "points");
            Assert.That(splines[0].PointCount, Is.GreaterThan(30));
        }
    }
}
