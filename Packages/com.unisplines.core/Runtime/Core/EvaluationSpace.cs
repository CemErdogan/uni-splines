using Unity.Mathematics;

namespace UniSplines
{
    readonly unsafe struct EvaluationSpace
    {
        public readonly CubicSegment* Segments;
        public readonly SegmentAttributes* Attributes;
        public readonly SegmentFrame* Frames;
        public readonly float* DirectionThresholds;
        public readonly float3 FallbackForward;
        public readonly float3 PlaneUp;

        public EvaluationSpace(CubicSegment* segments, SegmentAttributes* attributes, SegmentFrame* frames, float* directionThresholds, float3 fallbackForward, float3 planeUp)
        {
            Segments = segments;
            Attributes = attributes;
            Frames = frames;
            DirectionThresholds = directionThresholds;
            FallbackForward = fallbackForward;
            PlaneUp = planeUp;
        }
    }
}
