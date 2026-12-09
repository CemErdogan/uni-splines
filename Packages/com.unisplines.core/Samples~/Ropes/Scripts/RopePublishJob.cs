using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Samples.Ropes
{
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public struct RopePublishJob : IJob
    {
        const float EpsilonSq = 1e-10f;

        [ReadOnly] public NativeArray<float3> Before;
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float3> Ends;
        public NativeArray<float3> Normals;
        public NativeArray<ControlPoint> Points;
        public float Blend;
        public int Count;

        public void Execute()
        {
            var strands = Positions.Length / Count;
            for (var s = 0; s < strands; s++)
            {
                var first = s * Count;
                var last = first + Count - 1;
                var startShift = Ends[2 * s] - math.lerp(Before[first], Positions[first], Blend);
                var endShift = Ends[2 * s + 1] - math.lerp(Before[last], Positions[last], Blend);
                for (var i = first; i <= last; i++)
                {
                    var point = Points[i];
                    point.Position = math.lerp(Before[i], Positions[i], Blend) + math.lerp(startShift, endShift, (i - first) / (float)(Count - 1));
                    Points[i] = point;
                }
                var normal = Normals[s];
                for (var i = first; i <= last; i++)
                {
                    var point = Points[i];
                    normal = Perpendicular(normal, Points[math.min(i + 1, last)].Position - Points[math.max(i - 1, first)].Position);
                    point.Normal = normal;
                    Points[i] = point;
                    if (i == first) Normals[s] = normal;
                }
            }
        }

        static float3 Perpendicular(float3 normal, float3 along)
        {
            var lengthSq = math.lengthsq(along);
            if (lengthSq < EpsilonSq) return normal;
            var flat = normal - along * (math.dot(normal, along) / lengthSq);
            var flatSq = math.lengthsq(flat);
            if (flatSq > EpsilonSq) return flat * math.rsqrt(flatSq);
            var size = math.abs(along);
            var axis = size.x <= size.y && size.x <= size.z ? math.right() : size.y <= size.z ? math.up() : math.forward();
            return math.normalize(math.cross(along, axis));
        }
    }
}
