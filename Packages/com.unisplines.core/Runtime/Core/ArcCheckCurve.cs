using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace UniSplines
{
    readonly struct ArcCheckCurve
    {
        const float Gauss5Node1 = 0.53846931f;
        const float Gauss5Node2 = 0.90617985f;
        const double Gauss5Weight0 = 0.5688888888888889;
        const double Gauss5Weight1 = 0.4786286704993665;
        const double Gauss5Weight2 = 0.2369268850561891;
        const float Gauss4Node0 = 0.33998104f;
        const float Gauss4Node1 = 0.86113631f;
        const double Gauss4Weight0 = 0.6521451548625461;
        const double Gauss4Weight1 = 0.3478548451374538;
        const float SmoothSpeedRatio = 0.5f;
        const double SmoothTolerance = 2e-7;
        const float MinScale = 1e-15f;
        const float MaxScale = 1e18f;

        readonly float3 _a;
        readonly float3 _b;
        readonly float3 _c;

        public ArcCheckCurve(in CubicSegment segment)
        {
            _a = segment.C1.xyz;
            _b = 2f * segment.C2.xyz;
            _c = 3f * segment.C3.xyz;
        }

        float4 Speed(float4 u)
        {
            var x = math.mad(math.mad(_c.x, u, _b.x), u, _a.x);
            var y = math.mad(math.mad(_c.y, u, _b.y), u, _a.y);
            var z = math.mad(math.mad(_c.z, u, _b.z), u, _a.z);
            return math.sqrt(x * x + y * y + z * z);
        }

        public double4 Gauss5(float4 from, float4 to)
        {
            var minimum = new float4(float.MaxValue);
            return Gauss5(from, to, ref minimum);
        }

        double4 Gauss5(float4 from, float4 to, ref float4 minimum)
        {
            var half = 0.5f * (to - from);
            var mid = from + half;
            var s0 = Speed(mid);
            var s1 = Speed(mid - half * Gauss5Node1);
            var s2 = Speed(mid + half * Gauss5Node1);
            var s3 = Speed(mid - half * Gauss5Node2);
            var s4 = Speed(mid + half * Gauss5Node2);
            minimum = math.min(math.min(minimum, s0), math.min(math.min(s1, s2), math.min(s3, s4)));
            var sum = Gauss5Weight0 * (double4)s0 + Gauss5Weight1 * ((double4)s1 + (double4)s2) + Gauss5Weight2 * ((double4)s3 + (double4)s4);
            return sum * (double4)half;
        }

        double4 Gauss4(float4 from, float4 to, ref float4 minimum)
        {
            var half = 0.5f * (to - from);
            var mid = from + half;
            var s0 = Speed(mid - half * Gauss4Node0);
            var s1 = Speed(mid + half * Gauss4Node0);
            var s2 = Speed(mid - half * Gauss4Node1);
            var s3 = Speed(mid + half * Gauss4Node1);
            minimum = math.min(minimum, math.min(math.min(s0, s1), math.min(s2, s3)));
            var sum = Gauss4Weight0 * ((double4)s0 + (double4)s1) + Gauss4Weight1 * ((double4)s2 + (double4)s3);
            return sum * (double4)half;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool Quarters(out double4 lengths, out double4 scales)
        {
            var starts = new float4(0f, 0.25f, 0.5f, 0.75f);
            var mids = starts + 0.125f;
            var ends = starts + 0.25f;
            var scale = math.length(_a) + math.length(_b) + math.length(_c);
            var lowest = SmoothSpeedRatio * scale;
            var minimum = new float4(float.MaxValue);
            var wholes = Gauss5(starts, ends, ref minimum);
            if (math.cmin(minimum) <= lowest || scale < MinScale || scale > MaxScale)
            {
                lengths = wholes;
                scales = 1.0;
                return false;
            }
            lengths = Gauss4(starts, mids, ref minimum) + Gauss4(mids, ends, ref minimum);
            scales = lengths / wholes;
            return math.cmin(minimum) > lowest && math.all(math.abs(wholes - lengths) <= SmoothTolerance * lengths);
        }
    }
}
