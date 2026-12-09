using System;
using Unity.Mathematics;

namespace UniSplines
{
    [Serializable]
    public struct ModifierRegion
    {
        const double MinSpan = 1e-9;

        public double Start;
        public double End;
        public float CenterStart;
        public float CenterEnd;
        public float Blend;

        public ModifierRegion(double start, double end, float centerStart = 0f, float centerEnd = 1f, float blend = 1f)
        {
            Start = start;
            End = end;
            CenterStart = centerStart;
            CenterEnd = centerEnd;
            Blend = blend;
        }

        public bool Wraps => Start > End;

        public float Weight(double percent)
        {
            var wraps = Start > End;
            var span = wraps ? 1.0 - Start + End : End - Start;
            var offset = percent - Start;
            if (wraps && offset < 0.0) offset += 1.0;
            if (offset < 0.0 || offset > span) return 0f;
            if (span < MinSpan) return Blend;
            var t = (float)(offset / span);
            var innerStart = math.saturate(CenterStart);
            var innerEnd = math.max(math.saturate(CenterEnd), innerStart);
            if (t < innerStart) return math.smoothstep(0f, innerStart, t) * Blend;
            if (t > innerEnd) return (1f - math.smoothstep(innerEnd, 1f, t)) * Blend;
            return Blend;
        }
    }
}
