using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SampleScan
    {
        const float MinChordLengthSq = 1e-12f;

        [BurstCompile]
        public static void NearestChord([NoAlias] BakedSample* samples, int first, int last, float firstWeight, float lastWeight, in float3 position, ref int bestChord, ref float bestWeight, ref float bestDistanceSq)
        {
            for (var i = first; i <= last; i++)
            {
                var a = samples[i].PositionSize.xyz;
                var chord = samples[i + 1].PositionSize.xyz - a;
                var lengthSq = math.lengthsq(chord);
                var low = i == first ? firstWeight : 0f;
                var high = i == last ? lastWeight : 1f;
                var weight = lengthSq > MinChordLengthSq ? math.clamp(math.dot(position - a, chord) / lengthSq, low, high) : low;
                var distanceSq = math.lengthsq(a + chord * weight - position);
                if (distanceSq >= bestDistanceSq) continue;
                bestDistanceSq = distanceSq;
                bestChord = i;
                bestWeight = weight;
            }
        }

        [BurstCompile]
        public static void EvaluateRange(in SampleView view, double from, double to, [NoAlias] CurveSample* results, int count)
        {
            var source = view;
            var step = count > 1 ? 1.0 / (count - 1) : 0.0;
            for (var i = 0; i < count; i++) results[i] = source.Evaluate(math.lerp(from, to, i * step));
        }

        [BurstCompile]
        public static void EvaluatePositionRange(in SampleView view, double from, double to, [NoAlias] float3* positions, int count)
        {
            var source = view;
            var step = count > 1 ? 1.0 / (count - 1) : 0.0;
            for (var i = 0; i < count; i++) positions[i] = source.EvaluatePosition(math.lerp(from, to, i * step));
        }
    }
}
