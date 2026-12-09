using Unity.Mathematics;

namespace UniSplines
{
    struct SegmentBox
    {
        public float4 Min;
        public float4 Max;

        public float DistanceSq(float4 point)
        {
            var gap = math.max(math.max(Min - point, point - Max), 0f);
            return math.dot(gap, gap);
        }
    }
}
