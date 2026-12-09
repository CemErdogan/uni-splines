using Unity.Mathematics;

namespace UniSplines
{
    struct TextPlacement
    {
        public float4x4 WorldToLocal;
        public float Scale;
        public float Origin;
        public float Start;
        public float Baseline;
        public float VerticalOffset;
    }
}
