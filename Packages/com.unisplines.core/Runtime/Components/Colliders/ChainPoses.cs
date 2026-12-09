using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class ChainPoses
    {
        public static int Count(int sampleCount, int spacing)
        {
            return sampleCount < 2 ? 0 : (sampleCount - 2) / math.max(spacing, 1) + 1;
        }

        [BurstCompile]
        public static void Build(CurveSample* samples, int sampleCount, int spacing, ChainPose* output, int count)
        {
            spacing = math.max(spacing, 1);
            for (var i = 0; i < count; i++)
            {
                var first = i * spacing;
                var last = math.min(first + spacing, sampleCount - 1);
                var a = samples[first];
                var b = samples[last];
                var span = b.Position - a.Position;
                var length = math.length(span);
                var forward = SplineMath.TryNormalize(span, out var direction) ? direction : a.Forward;
                var up = SplineMath.OrthonormalUp(forward, a.Up + b.Up);
                output[i] = new ChainPose
                {
                    Position = (a.Position + b.Position) * 0.5f,
                    Rotation = quaternion.LookRotation(forward, up),
                    Length = length,
                    Size = (a.Size + b.Size) * 0.5f
                };
            }
        }
    }
}
