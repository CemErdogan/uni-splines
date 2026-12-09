using Unity.Mathematics;

namespace UniSplines.Tests
{
    static class ReferenceCurves
    {
        static readonly double[] GaussNodes = { 0.0, -0.5384693101056831, 0.5384693101056831, -0.9061798459386640, 0.9061798459386640 };
        static readonly double[] GaussWeights = { 0.5688888888888889, 0.4786286704993665, 0.4786286704993665, 0.2369268850561891, 0.2369268850561891 };

        public static double3 ControlPosition(ControlPoint[] points, bool closed, int index)
        {
            var n = points.Length;
            if (closed) return ToDouble(points[((index % n) + n) % n].Position);
            if (index < 0) return 2.0 * ToDouble(points[0].Position) - ToDouble(points[1].Position);
            if (index >= n) return 2.0 * ToDouble(points[n - 1].Position) - ToDouble(points[n - 2].Position);
            return ToDouble(points[index].Position);
        }

        static double3 ToDouble(float3 value)
        {
            return new double3(value.x, value.y, value.z);
        }

        public static double3 SegmentPosition(ControlPoint[] points, SplineType type, bool closed, double alpha, int segment, double u)
        {
            switch (type)
            {
                case SplineType.Bezier:
                    var start = points[segment];
                    var end = points[(segment + 1) % points.Length];
                    var b0 = ToDouble(start.Position);
                    var b3 = ToDouble(end.Position);
                    if (IsStraightBezier(start, end)) return math.lerp(b0, b3, u);
                    return DeCasteljau(b0, b0 + ToDouble(start.TangentOut), b3 + ToDouble(end.TangentIn), b3, u);
                case SplineType.CatmullRom:
                    return BarryGoldman(ControlPosition(points, closed, segment - 1), ControlPosition(points, closed, segment), ControlPosition(points, closed, segment + 1), ControlPosition(points, closed, segment + 2), alpha, u);
                case SplineType.BSpline:
                    var controls = new double3[4];
                    for (var i = 0; i < 4; i++) controls[i] = ControlPosition(points, closed, segment - 1 + i);
                    return CoxDeBoor(controls, 3.0 + u);
                default:
                    return math.lerp(ControlPosition(points, closed, segment), ControlPosition(points, closed, segment + 1), u);
            }
        }

        public static bool IsStraightBezier(in ControlPoint start, in ControlPoint end)
        {
            return math.lengthsq(start.TangentOut) < 1e-12f && math.lengthsq(end.TangentIn) < 1e-12f;
        }

        public static double Speed(ControlPoint[] points, SplineType type, bool closed, double alpha, int segment, double u)
        {
            const double h = 1e-6;
            if (u + 2 * h <= 1.0)
            {
                var p0 = SegmentPosition(points, type, closed, alpha, segment, u);
                var p1 = SegmentPosition(points, type, closed, alpha, segment, u + h);
                var p2 = SegmentPosition(points, type, closed, alpha, segment, u + 2 * h);
                return math.length(-3.0 * p0 + 4.0 * p1 - p2) / (2.0 * h);
            }
            var q0 = SegmentPosition(points, type, closed, alpha, segment, u);
            var q1 = SegmentPosition(points, type, closed, alpha, segment, u - h);
            var q2 = SegmentPosition(points, type, closed, alpha, segment, u - 2 * h);
            return math.length(3.0 * q0 - 4.0 * q1 + q2) / (2.0 * h);
        }

        public static double ArcLength(ControlPoint[] points, SplineType type, bool closed, double alpha, int segment, double from, double to, int intervals = 512)
        {
            var sum = 0.0;
            var width = (to - from) / intervals;
            for (var i = 0; i < intervals; i++)
            {
                var mid = from + (i + 0.5) * width;
                for (var k = 0; k < GaussNodes.Length; k++) sum += GaussWeights[k] * Speed(points, type, closed, alpha, segment, mid + 0.5 * width * GaussNodes[k]);
            }
            return sum * 0.5 * width;
        }

        public static double3 DeCasteljau(double3 b0, double3 b1, double3 b2, double3 b3, double u)
        {
            var a0 = math.lerp(b0, b1, u);
            var a1 = math.lerp(b1, b2, u);
            var a2 = math.lerp(b2, b3, u);
            var c0 = math.lerp(a0, a1, u);
            var c1 = math.lerp(a1, a2, u);
            return math.lerp(c0, c1, u);
        }

        public static double3 BarryGoldman(double3 p0, double3 p1, double3 p2, double3 p3, double alpha, double u)
        {
            var t0 = 0.0;
            var t1 = t0 + math.pow(math.distance(p0, p1), alpha);
            var t2 = t1 + math.pow(math.distance(p1, p2), alpha);
            var t3 = t2 + math.pow(math.distance(p2, p3), alpha);
            var t = math.lerp(t1, t2, u);
            var a1 = Blend(p0, p1, t0, t1, t);
            var a2 = Blend(p1, p2, t1, t2, t);
            var a3 = Blend(p2, p3, t2, t3, t);
            var b1 = Blend(a1, a2, t0, t2, t);
            var b2 = Blend(a2, a3, t1, t3, t);
            return Blend(b1, b2, t1, t2, t);
        }

        static double3 Blend(double3 a, double3 b, double ta, double tb, double t)
        {
            return (tb - t) / (tb - ta) * a + (t - ta) / (tb - ta) * b;
        }

        public static double3 CoxDeBoor(double3[] controls, double x)
        {
            var result = double3.zero;
            for (var j = 0; j < controls.Length; j++) result += Basis(j, 3, x) * controls[j];
            return result;
        }

        static double Basis(int j, int degree, double x)
        {
            if (degree == 0) return j <= x && x < j + 1 ? 1.0 : 0.0;
            var left = (x - j) / degree * Basis(j, degree - 1, x);
            var right = (j + degree + 1 - x) / degree * Basis(j + 1, degree - 1, x);
            return left + right;
        }
    }
}
