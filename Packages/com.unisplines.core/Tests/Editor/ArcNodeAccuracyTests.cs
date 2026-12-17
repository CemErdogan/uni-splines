using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ArcNodeAccuracyTests
    {
        const int MaxDepth = 20;
        const int PanelsPerPiece = 32;

        static readonly double[] Nodes = { 0.0, -0.5384693101056831, 0.5384693101056831, -0.9061798459386640, 0.9061798459386640 };
        static readonly double[] Weights = { 0.5688888888888889, 0.4786286704993665, 0.4786286704993665, 0.2369268850561891, 0.2369268850561891 };

        static double Speed(in CubicSegment c, double u)
        {
            var a = new double3(c.C1.xyz);
            var b = 2.0 * new double3(c.C2.xyz);
            var d = 3.0 * new double3(c.C3.xyz);
            return math.length(a + u * (b + u * d));
        }

        static double Gauss(in CubicSegment c, double from, double to)
        {
            var half = 0.5 * (to - from);
            var mid = from + half;
            var sum = 0.0;
            for (var k = 0; k < Nodes.Length; k++) sum += Weights[k] * Speed(c, mid + half * Nodes[k]);
            return sum * half;
        }

        static double SlopeSq(in CubicSegment c, double u)
        {
            var a = new double3(c.C1.xyz);
            var b = 2.0 * new double3(c.C2.xyz);
            var d = 3.0 * new double3(c.C3.xyz);
            return math.dot(a + u * (b + u * d), b + 2.0 * u * d);
        }

        static List<double> Breaks(in CubicSegment c)
        {
            var breaks = new List<double> { 0.0 };
            const int samples = 256;
            for (var i = 0; i < samples; i++)
            {
                var low = (double)i / samples;
                var high = (double)(i + 1) / samples;
                if (SlopeSq(c, low) >= 0.0 || SlopeSq(c, high) <= 0.0) continue;
                for (var k = 0; k < 60; k++)
                {
                    var mid = 0.5 * (low + high);
                    if (SlopeSq(c, mid) < 0.0) low = mid;
                    else high = mid;
                }
                breaks.Add(0.5 * (low + high));
            }
            breaks.Add(1.0);
            return breaks;
        }

        static double Strict(in CubicSegment c, double from, double to, double scale, int depth)
        {
            var whole = Gauss(c, from, to);
            var mid = 0.5 * (from + to);
            var halves = Gauss(c, from, mid) + Gauss(c, mid, to);
            if (depth >= MaxDepth || math.abs(halves - whole) <= 1e-13 * scale * (to - from) + 1e-12 * halves) return halves;
            return Strict(c, from, mid, scale, depth + 1) + Strict(c, mid, to, scale, depth + 1);
        }

        internal sealed class Reference
        {
            public readonly List<double> Starts = new List<double>();
            public readonly List<double> Cumulative = new List<double> { 0.0 };
            public double Scale;
        }

        internal static Reference Build(in CubicSegment c)
        {
            var reference = new Reference { Scale = math.length(c.C1.xyz) + math.length(c.C2.xyz) + math.length(c.C3.xyz) };
            var breaks = Breaks(c);
            for (var b = 0; b + 1 < breaks.Count; b++)
            {
                for (var i = 0; i < PanelsPerPiece; i++)
                {
                    var from = breaks[b] + (breaks[b + 1] - breaks[b]) * i / PanelsPerPiece;
                    var to = breaks[b] + (breaks[b + 1] - breaks[b]) * (i + 1) / PanelsPerPiece;
                    reference.Starts.Add(from);
                    reference.Cumulative.Add(reference.Cumulative[reference.Cumulative.Count - 1] + Strict(c, from, to, reference.Scale, 0));
                }
            }
            reference.Starts.Add(1.0);
            return reference;
        }

        internal static double At(in CubicSegment c, Reference reference, double u)
        {
            var j = 0;
            while (j < reference.Starts.Count - 2 && reference.Starts[j + 1] <= u) j++;
            return reference.Cumulative[j] + Strict(c, reference.Starts[j], u, reference.Scale, 0);
        }

        internal static ControlPoint[] Wild(uint seed, int count, float tangent, float zeroInFraction)
        {
            var random = new Unity.Mathematics.Random(seed);
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                points[i] = new ControlPoint(random.NextFloat3(-10f, 10f)) { Mode = TangentMode.Broken };
                points[i].TangentIn = random.NextFloat() < zeroInFraction ? float3.zero : random.NextFloat3(-tangent, tangent);
                points[i].TangentOut = random.NextFloat3(-tangent, tangent);
            }
            return points;
        }

        static unsafe void Collect(string name, ControlPoint[] points, SplineType type)
        {
            using var spline = TestSplines.Create(points, type, false);
            var nodeErrors = new List<double>();
            var lengthErrors = new List<double>();
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var segment = spline.Segments[s];
                var arc = spline.Arcs[s];
                var reference = Build(segment);
                var length = reference.Cumulative[reference.Cumulative.Count - 1];
                if (length <= 1e-9) continue;
                lengthErrors.Add(math.abs(arc.Length - length) / length);
                Assert.That(lengthErrors[lengthErrors.Count - 1], Is.LessThan(1e-6), $"{name} segment={s} length");
                for (var k = 1; k < SegmentArc.CellCount; k++)
                {
                    var error = math.abs(At(segment, reference, arc.Cells[k * 4]) - k * (double)arc.Length / SegmentArc.CellCount) / length;
                    nodeErrors.Add(error);
                    Assert.That(error, Is.LessThan(1e-6), $"{name} segment={s} node={k}");
                }
            }
            nodeErrors.Sort();
            lengthErrors.Sort();
            Debug.Log($"[accuracy] nodes-{name} p99={nodeErrors[(int)(0.99 * nodeErrors.Count)]:E2} max={nodeErrors[nodeErrors.Count - 1]:E2} length-max={lengthErrors[lengthErrors.Count - 1]:E2}");
        }

        [Test]
        public void NodesAndLengthsOnWildSegments()
        {
            Collect("catmull-rom", TestSplines.RandomPoints(501, 300), SplineType.CatmullRom);
            Collect("bezier", TestSplines.RandomPoints(503, 300), SplineType.Bezier);
            Collect("bezier-wild", Wild(504, 300, 15f, 0f), SplineType.Bezier);
            Collect("bezier-one-sided", Wild(505, 300, 5f, 0.5f), SplineType.Bezier);
        }
    }
}
