using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class Collider2DPoints
    {
        const float LoopDistanceSq = 1e-10f;
        const float MinDirectionSq = 1e-14f;

        public static bool IsLoop(CurveSample* samples, int count)
        {
            return count > 3 && math.distancesq(samples[0].Position, samples[count - 1].Position) < LoopDistanceSq;
        }

        [BurstCompile]
        public static void Line(CurveSample* samples, int count, in float4x4 worldToLocal, float offset, float2* output)
        {
            for (var i = 0; i < count; i++) output[i] = Point(samples, count, worldToLocal, i, offset);
        }

        [BurstCompile]
        public static void Outline(CurveSample* samples, int count, in float4x4 worldToLocal, float halfWidth, float offset, int loop, float2* output)
        {
            if (loop != 0)
            {
                var unique = count - 1;
                for (var i = 0; i < unique; i++)
                {
                    var width = halfWidth * samples[i].Size;
                    output[i] = Point(samples, count, worldToLocal, i, offset - width);
                    output[unique + i] = Point(samples, count, worldToLocal, i, offset + width);
                }
                return;
            }
            for (var i = 0; i < count; i++)
            {
                var width = halfWidth * samples[i].Size;
                output[i] = Point(samples, count, worldToLocal, i, offset - width);
                output[2 * count - 1 - i] = Point(samples, count, worldToLocal, i, offset + width);
            }
        }

        static float2 Point(CurveSample* samples, int count, in float4x4 worldToLocal, int index, float offset)
        {
            var local = math.mul(worldToLocal, new float4(samples[index].Position, 1f)).xy;
            if (offset == 0f) return local;
            var direction = math.mul(worldToLocal, new float4(samples[index].Forward, 0f)).xy;
            if (math.lengthsq(direction) < MinDirectionSq)
            {
                var next = math.min(index + 1, count - 1);
                var previous = math.max(index - 1, 0);
                direction = math.mul(worldToLocal, new float4(samples[next].Position - samples[previous].Position, 0f)).xy;
            }
            var length = math.lengthsq(direction);
            if (length < MinDirectionSq) return local;
            direction *= math.rsqrt(length);
            return local + new float2(direction.y, -direction.x) * offset;
        }
    }
}
