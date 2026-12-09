using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineRange
    {
        const int Chunk = 64;

        [BurstCompile]
        public static void EvaluateRange(SplineData* data, double from, double to, in ParameterWindow window, byte cached, [NoAlias] CurveSample* samples, int count)
        {
            var parameters = stackalloc double[Chunk];
            var step = Step(count);
            for (var start = 0; start < count; start += Chunk)
            {
                var length = math.min(Chunk, count - start);
                for (var i = 0; i < length; i++) parameters[i] = window.Unclip(math.lerp(from, to, (start + i) * step));
                var output = samples + start;
                if (cached != 0) SplineCache.EvaluateCachedBatch(data, parameters, output, length);
                else SplineEvaluator.EvaluateBatch(data, parameters, output, length);
                if (window.Active == 0) continue;
                for (var i = 0; i < length; i++) output[i].Percent = window.Label(math.lerp(from, to, (start + i) * step), output[i].Percent);
            }
        }

        [BurstCompile]
        public static void EvaluatePositionRange(SplineData* data, double from, double to, in ParameterWindow window, byte cached, [NoAlias] float3* positions, int count)
        {
            var parameters = stackalloc double[Chunk];
            var step = Step(count);
            for (var start = 0; start < count; start += Chunk)
            {
                var length = math.min(Chunk, count - start);
                for (var i = 0; i < length; i++) parameters[i] = window.Unclip(math.lerp(from, to, (start + i) * step));
                if (cached != 0) SplineCache.EvaluateCachedPositionBatch(data, parameters, positions + start, length);
                else SplineEvaluator.EvaluatePositionBatch(data, parameters, positions + start, length);
            }
        }

        [BurstCompile]
        public static void EvaluateMappedPositions(SplineData* data, [NoAlias] double* percents, in ParameterWindow window, [NoAlias] float3* positions, int count)
        {
            var parameters = stackalloc double[Chunk];
            for (var start = 0; start < count; start += Chunk)
            {
                var length = math.min(Chunk, count - start);
                for (var i = 0; i < length; i++) parameters[i] = window.Unclip(percents[start + i]);
                SplineEvaluator.EvaluatePositionBatch(data, parameters, positions + start, length);
            }
        }

        [BurstCompile]
        public static void EvaluateUniformRange(SplineData* data, double from, double to, in ParameterWindow window, [NoAlias] CurveSample* samples, int count)
        {
            var segmentCount = data->Segments.Length;
            var total = segmentCount == 0 ? 0.0 : SplineLocator.TotalLength(data);
            var step = Step(count);
            if (total <= 0.0)
            {
                for (var i = 0; i < count; i++)
                {
                    var percent = math.lerp(from, to, i * step);
                    var sample = SplineEvaluator.Sample(data, window.Unclip(percent));
                    sample.Percent = window.Label(percent, sample.Percent);
                    samples[i] = sample;
                }
                return;
            }
            var origin = window.Active == 0 ? 0.0 : SplineLocator.DistanceAtPercent(data, window.From, segmentCount);
            var startDistance = WindowDistance(data, window, from, origin, total, segmentCount);
            var endDistance = WindowDistance(data, window, to, origin, total, segmentCount);
            var space = data->WorldSpace;
            for (var i = 0; i < count; i++)
            {
                var distance = SplineLocator.WrapDistance(data, origin + math.lerp(startDistance, endDistance, i * step), total);
                SplineLocator.LocateDistance(data, distance, segmentCount, out var segment, out var u);
                var sample = SplineEvaluator.SegmentSample(data, space, segment, u, SplineLocator.PercentOf(data, distance, segmentCount, segment, u));
                sample.Percent = window.Clip(sample.Percent);
                samples[i] = sample;
            }
        }

        static double WindowDistance(SplineData* data, in ParameterWindow window, double percent, double origin, double total, int segmentCount)
        {
            return window.Distance(SplineLocator.DistanceAtPercent(data, window.Unclip(percent), segmentCount), origin, total);
        }

        static double Step(int count)
        {
            return count > 1 ? 1.0 / (count - 1) : 0.0;
        }
    }
}
