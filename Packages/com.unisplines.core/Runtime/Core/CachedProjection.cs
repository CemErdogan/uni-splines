using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class CachedProjection
    {
        const float MinChordLengthSq = 1e-30f;

        [BurstCompile]
        public static void Project(SplineData* data, in float3 position, double from, double to, out NearestPoint nearest)
        {
            nearest = Nearest(data, position, from, to);
        }

        [BurstCompile]
        public static void ProjectSample(SplineData* data, in float3 position, double from, double to, out CurveSample sample)
        {
            SplineProjection.OrderRange(ref from, ref to);
            if (!NearestChord(data, position, from, to, out var index, out var weight, out var percent))
            {
                SplineProjection.ProjectSample(data, position, from, to, out sample);
                return;
            }
            sample = CurveSample.Lerp(SplineCache.ReadSample(data, index), SplineCache.ReadSample(data, index + 1), weight);
            sample.Percent = percent;
        }

        [BurstCompile]
        public static void ProjectBatch(SplineData* data, [NoAlias] float3* positions, [NoAlias] NearestPoint* results, int count, double from, double to)
        {
            for (var i = 0; i < count; i++) results[i] = Nearest(data, positions[i], from, to);
        }

        static NearestPoint Nearest(SplineData* data, float3 position, double from, double to)
        {
            SplineProjection.OrderRange(ref from, ref to);
            if (!NearestChord(data, position, from, to, out var index, out var weight, out var percent))
            {
                return SplineProjection.Nearest(data, position, from, to, false, 0.0, out _, out _);
            }
            var samples = data->WorldSamples;
            var point = math.lerp(samples[index].PositionSize.xyz, samples[index + 1].PositionSize.xyz, weight);
            return new NearestPoint { Percent = percent, Position = point, Distance = math.distance(point, position) };
        }

        static bool NearestChord(SplineData* data, float3 position, double from, double to, out int index, out float weight, out double percent)
        {
            var count = data->Samples.Length;
            index = 0;
            weight = 0f;
            percent = 0.0;
            if (count < 2) return false;
            var parameters = data->SampleParameters.Ptr;
            var first = from > 0.0 ? ArcLeaves.Locate(parameters, count, from) : 0;
            var last = to < 1.0 ? FirstAtOrAbove(parameters, count, to) - 1 : count - 2;
            first = math.clamp(first, 0, count - 2);
            last = math.clamp(last, first, count - 2);
            Scan(data->WorldSamples, first, last, position, out index, out weight);
            var start = parameters[index];
            var end = parameters[index + 1];
            percent = math.clamp(start + (end - start) * weight, from, to);
            var span = end - start;
            weight = span > 0.0 ? (float)math.saturate((percent - start) / span) : 0f;
            return true;
        }

        static int FirstAtOrAbove(double* parameters, int count, double value)
        {
            var low = 0;
            var high = count - 1;
            while (low < high)
            {
                var middle = (low + high) >> 1;
                if (parameters[middle] >= value) high = middle;
                else low = middle + 1;
            }
            return low;
        }

        static void Scan(BakedSample* samples, int first, int last, float3 position, out int index, out float weight)
        {
            var bestSq4 = new float4(float.MaxValue);
            var index4 = new int4(first);
            var weight4 = float4.zero;
            var lanes = new int4(0, 1, 2, 3);
            var qx = position.x;
            var qy = position.y;
            var qz = position.z;
            var i = first;
            for (; i + 3 <= last; i += 4)
            {
                var block = math.transpose(new float4x4(samples[i].PositionSize, samples[i + 1].PositionSize, samples[i + 2].PositionSize, samples[i + 3].PositionSize));
                var next = samples[i + 4].PositionSize;
                var ax = block.c0 - qx;
                var ay = block.c1 - qy;
                var az = block.c2 - qz;
                var ex = new float4(block.c0.yzw, next.x) - qx - ax;
                var ey = new float4(block.c1.yzw, next.y) - qy - ay;
                var ez = new float4(block.c2.yzw, next.z) - qz - az;
                var lengthSq = ex * ex + ey * ey + ez * ez;
                var t = math.saturate(-(ax * ex + ay * ey + az * ez) / math.max(lengthSq, MinChordLengthSq));
                var rx = ax + t * ex;
                var ry = ay + t * ey;
                var rz = az + t * ez;
                var distanceSq = rx * rx + ry * ry + rz * rz;
                var closer = distanceSq < bestSq4;
                bestSq4 = math.select(bestSq4, distanceSq, closer);
                index4 = math.select(index4, i + lanes, closer);
                weight4 = math.select(weight4, t, closer);
            }
            var bestSq = float.MaxValue;
            index = first;
            weight = 0f;
            for (var lane = 0; lane < 4; lane++)
            {
                if (bestSq4[lane] > bestSq || bestSq4[lane] == bestSq && index4[lane] > index) continue;
                bestSq = bestSq4[lane];
                index = index4[lane];
                weight = weight4[lane];
            }
            for (; i <= last; i++)
            {
                var a = samples[i].PositionSize.xyz - position;
                var e = samples[i + 1].PositionSize.xyz - samples[i].PositionSize.xyz;
                var t = math.saturate(-math.dot(a, e) / math.max(math.dot(e, e), MinChordLengthSq));
                var r = a + t * e;
                var distanceSq = math.dot(r, r);
                if (distanceSq >= bestSq) continue;
                bestSq = distanceSq;
                index = i;
                weight = t;
            }
        }
    }
}
