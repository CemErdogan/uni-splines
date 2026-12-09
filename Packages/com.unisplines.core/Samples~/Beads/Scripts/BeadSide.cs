using Unity.Mathematics;

namespace UniSplines.Samples.Beads
{
    public struct BeadSide
    {
        public const float Rush = 2f;

        public float Junction;
        public float FeederLength;
        public float FeederStart;
        public float FeederCatch;
        public float FeederQueue;
        public float MainFlow;
        public float FeederFlow;

        public float FeederMoved(float travelled)
        {
            return Rush * math.clamp(travelled - FeederStart, 0f, FeederCatch - FeederStart) + math.max(travelled - FeederCatch, 0f);
        }
    }
}
