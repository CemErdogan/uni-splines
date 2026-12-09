using Unity.Mathematics;

namespace UniSplines
{
    struct RuleData
    {
        public RuleKind Kind;
        public float3 Axis;
        public float Amplitude;
        public float Frequency;
        public float Phase;

        public static float Position(int index, int count)
        {
            return count > 1 ? index / (float)(count - 1) : 0f;
        }

        float Angle(int index, int count)
        {
            return 2f * math.PI * (Frequency * Position(index, count) + Phase);
        }

        public float3 Offset(int index, int count)
        {
            var angle = Angle(index, count);
            if (Kind == RuleKind.Spiral) return new float3(math.cos(angle), math.sin(angle), 0f) * Amplitude;
            return Axis * (Amplitude * math.sin(angle));
        }

        public float3 Rotation(int index, int count)
        {
            var angle = Angle(index, count);
            if (Kind == RuleKind.Spiral) return new float3(0f, 0f, math.degrees(angle));
            return Axis * (Amplitude * math.sin(angle));
        }

        public float3 Scale(int index, int count)
        {
            return 1f + Offset(index, count);
        }
    }
}
