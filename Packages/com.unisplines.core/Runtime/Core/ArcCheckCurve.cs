using Unity.Mathematics;

namespace UniSplines
{
    readonly struct ArcCheckCurve
    {
        const float Node1 = 0.53846931f;
        const float Node2 = 0.90617985f;
        const float Weight0 = 0.56888889f;
        const float Weight1 = 0.47862867f;
        const float Weight2 = 0.23692689f;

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
            var half = 0.5f * (to - from);
            var mid = from + half;
            var sum = Weight0 * Speed(mid)
                + Weight1 * (Speed(mid - half * Node1) + Speed(mid + half * Node1))
                + Weight2 * (Speed(mid - half * Node2) + Speed(mid + half * Node2));
            return sum * half;
        }
    }
}
