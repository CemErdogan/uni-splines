using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public static partial class SplineOps
    {
        const double MinCatenarySpanRatio = 1e-6;
        const double CatenaryTolerance = 1e-12;
        const double MaxCatenaryEta = 700.0;
        const int CatenaryIterations = 100;

        struct Catenary
        {
            public double3 Start;
            public double3 End;
            public double3 Horizontal;
            public double3 Up;
            public double A;
            public double Theta;
            public double Length;
            public bool Straight;

            public double3 Position(double distance)
            {
                if (Straight) return math.lerp(Start, End, distance / math.max(Length, 1e-300));
                var theta = Math.Asinh(math.sinh(Theta) + distance / A);
                var height = 2.0 * A * math.sinh((theta + Theta) * 0.5) * math.sinh((theta - Theta) * 0.5);
                return Start + Horizontal * (A * (theta - Theta)) + Up * height;
            }

            public double3 Direction(double distance)
            {
                if (Straight) return math.normalizesafe(End - Start);
                var theta = Math.Asinh(math.sinh(Theta) + distance / A);
                return Horizontal / math.cosh(theta) + Up * math.tanh(theta);
            }
        }

        public static void CatenaryBySlack(ReadOnlySpan<ControlPoint> points, bool closed, SplineType type, float3 gravity, float slack, int pointsPerSpan, NativeList<ControlPoint> output)
        {
            AddCatenaries(points, closed, type, gravity, slack, false, pointsPerSpan, output);
        }

        public static void CatenaryBySag(ReadOnlySpan<ControlPoint> points, bool closed, SplineType type, float3 gravity, float sag, int pointsPerSpan, NativeList<ControlPoint> output)
        {
            AddCatenaries(points, closed, type, gravity, sag, true, pointsPerSpan, output);
        }

        static void AddCatenaries(ReadOnlySpan<ControlPoint> points, bool closed, SplineType type, float3 gravity, float amount, bool bySag, int pointsPerSpan, NativeList<ControlPoint> output)
        {
            output.Clear();
            var count = points.Length;
            if (count < 2 || pointsPerSpan < 1 || !SplineMath.TryNormalize(-gravity, out var up))
            {
                for (var i = 0; i < count; i++) output.Add(points[i]);
                return;
            }
            var spanCount = closed ? count : count - 1;
            var bezier = type == SplineType.Bezier;
            var pendingIn = float3.zero;
            for (var i = 0; i < count; i++)
            {
                var point = points[i];
                if (bezier && i > 0)
                {
                    point.TangentIn = pendingIn;
                    point.Mode = Relax(point.Mode, point.TangentIn, point.TangentOut);
                }
                output.Add(point);
                if (i >= spanCount) continue;
                var end = points[SplineMath.Wrap(i + 1, count)];
                var curve = Solve(point.Position, end.Position, up, math.max(amount, 0f), bySag);
                var spacing = curve.Length / (pointsPerSpan + 1);
                var handle = spacing / 3.0;
                if (bezier)
                {
                    ref var startPoint = ref output.ElementAt(output.Length - 1);
                    startPoint.TangentOut = (float3)(curve.Direction(0.0) * handle);
                    startPoint.Mode = Relax(startPoint.Mode, startPoint.TangentIn, startPoint.TangentOut);
                    pendingIn = (float3)(-curve.Direction(curve.Length) * handle);
                }
                for (var j = 1; j <= pointsPerSpan; j++)
                {
                    var distance = spacing * j;
                    var inserted = ControlPoint.Lerp(point, end, j / (float)(pointsPerSpan + 1));
                    inserted.Normal = SplineMath.UnitOr(inserted.Normal, point.Normal);
                    inserted.Position = (float3)curve.Position(distance);
                    var tangent = bezier ? (float3)(curve.Direction(distance) * handle) : float3.zero;
                    inserted.TangentIn = -tangent;
                    inserted.TangentOut = tangent;
                    inserted.Mode = TangentMode.Mirrored;
                    output.Add(inserted);
                }
            }
            if (!bezier || !closed) return;
            ref var first = ref output.ElementAt(0);
            first.TangentIn = pendingIn;
            first.Mode = Relax(first.Mode, first.TangentIn, first.TangentOut);
        }

        static Catenary Solve(float3 start, float3 end, float3 up, float amount, bool bySag)
        {
            var curve = new Catenary
            {
                Start = start,
                End = end,
                Up = up,
                Straight = true
            };
            var chord = curve.End - curve.Start;
            var chordLength = math.length(chord);
            curve.Length = chordLength;
            var rise = math.dot(chord, curve.Up);
            var horizontal = chord - curve.Up * rise;
            var span = math.length(horizontal);
            if (amount <= 0f || chordLength <= 0.0 || span <= MinCatenarySpanRatio * chordLength) return curve;
            var target = bySag ? amount : math.sqrt(math.square(chordLength + amount) - rise * rise) / span;
            var eta = SolveEta(target, rise, span, bySag);
            if (eta <= 0.0) return curve;
            curve.Horizontal = horizontal / span;
            curve.A = span / (2.0 * eta);
            var middle = Math.Asinh(rise / (2.0 * curve.A * math.sinh(eta)));
            curve.Theta = middle - eta;
            curve.Length = curve.A * (math.sinh(middle + eta) - math.sinh(curve.Theta));
            curve.Straight = false;
            return curve;
        }

        static double SolveEta(double target, double rise, double span, bool bySag)
        {
            var low = 0.0;
            var high = 1.0;
            while (CatenaryResidual(high, target, rise, span, bySag) < 0.0 && high < MaxCatenaryEta) high = math.min(high * 2.0, MaxCatenaryEta);
            if (CatenaryResidual(high, target, rise, span, bySag) < 0.0) return high;
            var eta = high * 0.5;
            for (var i = 0; i < CatenaryIterations; i++)
            {
                var residual = CatenaryResidual(eta, target, rise, span, bySag);
                if (residual < 0.0) low = eta;
                else high = eta;
                if (high - low <= CatenaryTolerance * high) break;
                var step = CatenaryTolerance * 1e3 * math.max(eta, 1.0);
                var slope = (CatenaryResidual(eta + step, target, rise, span, bySag) - CatenaryResidual(eta - step, target, rise, span, bySag)) / (2.0 * step);
                var next = slope > 0.0 ? eta - residual / slope : 0.5 * (low + high);
                eta = next > low && next < high ? next : 0.5 * (low + high);
            }
            return eta;
        }

        static double CatenaryResidual(double eta, double target, double rise, double span, bool bySag)
        {
            eta = math.max(eta, 1e-12);
            if (!bySag) return math.sinh(eta) / eta - target;
            var a = span / (2.0 * eta);
            var middle = Math.Asinh(rise / (2.0 * a * math.sinh(eta)));
            return 0.5 * rise - 2.0 * a * math.sinh(middle - 0.5 * eta) * math.sinh(0.5 * eta) - target;
        }
    }
}
