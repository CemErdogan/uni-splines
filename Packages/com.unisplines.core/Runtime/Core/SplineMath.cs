using System.Runtime.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    static class SplineMath
    {
        public const float DirectionEpsilonSq = 1e-12f;
        public const float RelativeDegenerateSq = 1e-10f;
        const float UnitToleranceSq = 1e-7f;
        const float MinKnotIntervalSq = 1e-12f;

        public static float DirectionThresholdSq(in CubicSegment c)
        {
            var scaleSq = math.max(math.lengthsq(c.C1.xyz), math.max(math.lengthsq(c.C2.xyz), math.lengthsq(c.C3.xyz)));
            return math.max(scaleSq * RelativeDegenerateSq, DirectionEpsilonSq);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float KnotInterval(float3 a, float3 b, float alpha)
        {
            var distanceSq = math.max(math.distancesq(a, b), MinKnotIntervalSq);
            if (alpha == 0.5f) return math.sqrt(math.sqrt(distanceSq));
            if (alpha == 0f) return 1f;
            if (alpha == 1f) return math.sqrt(distanceSq);
            return math.pow(distanceSq, 0.5f * alpha);
        }

        public static bool TryNormalize(float3 vector, out float3 normalized)
        {
            return TryNormalize(vector, DirectionEpsilonSq, out normalized);
        }

        public static bool TryNormalize(float3 vector, float thresholdSq, out float3 normalized)
        {
            var lengthSq = math.dot(vector, vector);
            if (lengthSq < thresholdSq)
            {
                normalized = float3.zero;
                return false;
            }
            normalized = vector * math.rsqrt(lengthSq);
            return true;
        }

        public static float3 UnitOr(float3 vector, float3 fallback)
        {
            var lengthSq = math.dot(vector, vector);
            if (math.abs(lengthSq - 1f) <= UnitToleranceSq) return vector;
            return lengthSq < DirectionEpsilonSq ? fallback : vector * math.rsqrt(lengthSq);
        }

        public static float3 PerpendicularUp(float3 forward)
        {
            var s = math.select(1f, -1f, forward.z < 0f);
            var k = 1f / (s + forward.z);
            return new float3(-forward.x * forward.y * k, s - forward.y * forward.y * k, -forward.y);
        }

        public static float3 OrthonormalUp(float3 forward, float3 upHint)
        {
            return TryNormalize(upHint - forward * math.dot(upHint, forward), out var up) ? up : PerpendicularUp(forward);
        }

        public static bool Same(in float4x4 a, in float4x4 b)
        {
            return math.all(a.c0 == b.c0) && math.all(a.c1 == b.c1) && math.all(a.c2 == b.c2) && math.all(a.c3 == b.c3);
        }

        public static int Wrap(int index, int count)
        {
            var wrapped = index % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }

        public static unsafe float Ease(in UnsafeList<float> table, float x)
        {
            var length = table.Length;
            if (length < 2) return x;
            var scaled = math.saturate(x) * (length - 1);
            var index = math.min((int)scaled, length - 2);
            var values = table.Ptr;
            return math.lerp(values[index], values[index + 1], scaled - index);
        }
    }
}
