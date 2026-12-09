using Unity.Burst;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineCache
    {
        [BurstCompile]
        public static void EvaluateCached(SplineData* data, double t, out CurveSample sample)
        {
            sample = Cached(data, t);
        }

        [BurstCompile]
        public static void EvaluateCachedBatch(SplineData* data, [NoAlias] double* t, [NoAlias] CurveSample* samples, int count)
        {
            for (var i = 0; i < count; i++) samples[i] = Cached(data, t[i]);
        }

        [BurstCompile]
        public static void EvaluateCachedPosition(SplineData* data, double t, out float3 position)
        {
            position = CachedPosition(data, t);
        }

        [BurstCompile]
        public static void EvaluateCachedPositionBatch(SplineData* data, [NoAlias] double* t, [NoAlias] float3* positions, int count)
        {
            for (var i = 0; i < count; i++) positions[i] = CachedPosition(data, t[i]);
        }

        public static CurveSample ReadSample(SplineData* data, int index)
        {
            var baked = data->WorldSamples[index];
            var color = data->SampleColors.Ptr[index];
            return new CurveSample
            {
                Position = baked.PositionSize.xyz,
                Forward = baked.ForwardDistance.xyz,
                Up = data->WorldSampleUps[index],
                Size = baked.PositionSize.w,
                Color = new Color(color.x, color.y, color.z, color.w),
                Percent = data->SampleParameters.Ptr[index]
            };
        }

        static CurveSample Cached(SplineData* data, double t)
        {
            if (data->Samples.Length < 2) return SplineEvaluator.Sample(data, t);
            var percent = Locate(data, t, out var index, out var weight);
            var sample = CurveSample.Lerp(ReadSample(data, index), ReadSample(data, index + 1), weight);
            sample.Percent = percent;
            return sample;
        }

        static float3 CachedPosition(SplineData* data, double t)
        {
            if (data->Samples.Length < 2) return SplineEvaluator.Position(data, t);
            Locate(data, t, out var index, out var weight);
            var samples = data->WorldSamples;
            return math.lerp(samples[index].PositionSize.xyz, samples[index + 1].PositionSize.xyz, weight);
        }

        static double Locate(SplineData* data, double t, out int index, out float weight)
        {
            var count = data->Samples.Length;
            var percent = SplineLocator.WrapPercent(data, t);
            if (data->SampleMode == SampleMode.Uniform)
            {
                var scaled = percent * (count - 1);
                index = math.min((int)scaled, count - 2);
                weight = (float)(scaled - index);
                return percent;
            }
            var starts = data->SegmentSampleStarts.Ptr;
            SplineLocator.LocateParametric(percent, data->SegmentSampleStarts.Length - 1, out var segment, out var u);
            var samplesInSegment = starts[segment + 1] - starts[segment];
            var local = u * samplesInSegment;
            var step = math.max(math.min((int)local, samplesInSegment - 1), 0);
            index = math.min(starts[segment] + step, count - 2);
            weight = math.saturate(local - step);
            return percent;
        }
    }
}
