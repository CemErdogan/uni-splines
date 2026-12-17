using System;
using Unity.Mathematics;

namespace UniSplines
{
    [Serializable]
    public struct PolylineFit
    {
        public float Spacing;
        public int SmoothPasses;
        public float Smoothing;
        public int PinnedEnds;
        public float Tolerance;
        public float3 StartUp;
    }
}
